using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// A survivor's (or raider's) appearance on 0-XNPCCore's player body (EModelSdcsNpc, ScXnpc.IsBody): the
    /// face/hair archetype plus the four worn armor pieces. Vanilla never saves or network-sends a non-player's
    /// equipment, so the community registry keeps this and the mod re-applies it on every load.
    /// </summary>
    public sealed class Look
    {
        public bool Male = true;
        public string Race = "White";
        public int Variant = 1;
        public string Hair = "";
        public string HairColor = "";
        public string Mustache = "";
        public string Chops = "";
        public string Beard = "";
        public string Eyes = "Blue01";
        /// <summary>
        /// Armor item names; "" = nothing there. 0 to 3 the game's slots (Head, Chest, Hands, Feet); round CC1: 4 to 13 the Classic Clothing
        /// System's ten garments, worn instead of the four when Classic is set and that mod is there (ScClassic).
        /// </summary>
        public readonly string[] Gear = { "", "", "", "", "", "", "", "", "", "", "", "", "", "" };
        public readonly int[] Quality = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        /// <summary>Round CC1: how many places Gear has.</summary>
        public const int Places = 14;
        /// <summary>Round CC1: garments were given (places 4 to 13, even if all are bare by now).</summary>
        public bool Classic;
        /// <summary>Session flag: today's hair rules were applied to this look (ScLooks.Validate); says nothing about assets.</summary>
        public bool Validated;
        /// <summary>
        /// Vanity Vault ids (ScVanity): a body paint ("Sonja_Broken_Full_M"), a face paint ("Sonja_Broken") and one tattoo
        /// ("Maori 03 (Black Orchid) [Blend]"); "" = none. Kept when Vanity Vault is missing, so they come back with it.
        /// </summary>
        public string BodyPaint = "";
        public string FacePaint = "";
        public string Tattoo = "";
        /// <summary>
        /// Round 31: the face is a 0-XNPCCore character-creator character's (X17, ScLooks.AdoptFace), not one SC rolled - SC
        /// leaves its hair color alone (ScLooks.FixHairColor). Saved with the look (Encode's 13th field "C"), so a recruit
        /// keeps it; sc look's new face clears it.
        /// </summary>
        public bool CreatorFace;

        public bool HasPaint { get { return !string.IsNullOrEmpty(BodyPaint) || !string.IsNullOrEmpty(FacePaint) || !string.IsNullOrEmpty(Tattoo); } }

        public Look Clone()
        {
            var l = new Look { Male = Male, Race = Race, Variant = Variant, Hair = Hair, HairColor = HairColor, Mustache = Mustache, Chops = Chops, Beard = Beard, Eyes = Eyes, Validated = Validated,
                              BodyPaint = BodyPaint, FacePaint = FacePaint, Tattoo = Tattoo, CreatorFace = CreatorFace };
            for (int i = 0; i < Places; i++) { l.Gear[i] = Gear[i]; l.Quality[i] = Quality[i]; }
            l.Classic = Classic;
            return l;
        }

        public Archetype ToArchetype()
        {
            return new Archetype("scSurvivor", Male, _canCustomize: true)
            {
                Race = Race,
                Variant = Variant,
                Hair = Hair ?? "",
                HairColor = HairColor ?? "",
                MustacheName = Male ? (Mustache ?? "") : "",
                ChopsName = Male ? (Chops ?? "") : "",
                BeardName = Male ? (Beard ?? "") : "",
                EyeColorName = string.IsNullOrEmpty(Eyes) ? "Blue01" : Eyes
            };
        }

        /// <summary>
        /// "M|White|2|buzzcut|06 Black|1||3|Blue05" - no '=', ';' or newlines, so the registry's Clean() leaves it alone.
        /// Paints add "|body|face|tattoo" only when there are any: an unpainted look reads as before (older builds and
        /// portrait keys alike), and an older build reading a painted one stops at the eyes. Round 31: a creator face adds the
        /// three paint fields (empty when unpainted) and "|C"; every other look reads as before, and an older build reading
        /// one ignores the 13th field (and drops it at its next save).
        /// </summary>
        public string Encode()
        {
            string s = string.Join("|", new[] { Male ? "M" : "F", Race ?? "", Variant.ToString(CultureInfo.InvariantCulture), Hair ?? "", HairColor ?? "", Mustache ?? "", Chops ?? "", Beard ?? "", Eyes ?? "" });
            if (HasPaint || CreatorFace) s += "|" + (BodyPaint ?? "") + "|" + (FacePaint ?? "") + "|" + (Tattoo ?? "");
            return CreatorFace ? s + "|C" : s;
        }

        /// <summary>Fills this look from Encode()'s format; unknown/short input leaves the current values.</summary>
        public bool Decode(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            string[] p = s.Split('|');
            if (p.Length < 3) return false;
            Male = p[0].Trim().ToUpperInvariant() != "F";
            Race = p[1].Trim();
            int v; Variant = int.TryParse(p[2].Trim(), out v) ? Math.Max(1, v) : 1;
            if (p.Length > 3) Hair = p[3].Trim();
            if (p.Length > 4) HairColor = p[4].Trim();
            if (p.Length > 5) Mustache = p[5].Trim();
            if (p.Length > 6) Chops = p[6].Trim();
            if (p.Length > 7) Beard = p[7].Trim();
            if (p.Length > 8) Eyes = p[8].Trim();
            BodyPaint = p.Length > 9 ? p[9].Trim() : "";
            FacePaint = p.Length > 10 ? p[10].Trim() : "";
            Tattoo = p.Length > 11 ? p[11].Trim() : "";
            CreatorFace = p.Length > 12 && string.Equals(p[12].Trim(), "C", StringComparison.OrdinalIgnoreCase);   // round 31
            if (string.IsNullOrEmpty(Race)) Race = "White";
            Validated = false;
            return true;
        }

        /// <summary>
        /// "armorRaiderHelmet:3,armorRaiderOutfit:2,,armorRaiderBoots:4" in slot order. Round CC1: with garments the ten follow in the same way;
        /// an older build reads the first four and leaves the rest.
        /// </summary>
        public string EncodeGear()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < (Classic ? Places : 4); i++)
            {
                if (i > 0) sb.Append(',');
                if (!string.IsNullOrEmpty(Gear[i])) sb.Append(Gear[i]).Append(':').Append(Quality[i]);
            }
            return sb.ToString();
        }

        public void DecodeGear(string s)
        {
            for (int i = 0; i < Places; i++) { Gear[i] = ""; Quality[i] = 1; }
            Classic = false;
            if (string.IsNullOrEmpty(s)) return;
            string[] parts = s.Split(',');
            Classic = parts.Length > 4;                      // round CC1
            for (int i = 0; i < Places && i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) continue;
                int c = part.IndexOf(':');
                int q = 1;
                if (c > 0) { int.TryParse(part.Substring(c + 1), out q); part = part.Substring(0, c); }
                Gear[i] = part;
                Quality[i] = Math.Max(1, Math.Min(6, q));
            }
        }

        public bool HasGear
        {
            get { for (int i = 0; i < Places; i++) if (!string.IsNullOrEmpty(Gear[i])) return true; return false; }
        }
    }

    /// <summary>
    /// Everything about survivors that wear the player's body: rolling a look, the gear table, staging armor
    /// into the entity's equipment slots, and keeping the entity in step with its registry record.
    ///
    /// The community's survivors are 0-XNPCCore's own (ScXnpc.IsBody; decisions D2 and D11 - SC no longer defines survivor
    /// classes of its own): their model is built from ForEntity's look by Patches_Xnpc (X1), and a rebuild goes through
    /// XNPC's own mesh build (Rebuild). SC's raiders ride the same body since M10 (scRaider{Male,Female}T{1,2,3},
    /// ScXnpc.IsRaider) and are built the same way, their clothes rolled from RaiderGearSets (M10-D7). The old
    /// per-weapon raider classes, their class scans and the branches for SC's own player body (an exact EModelSDCS)
    /// went with the model shim in M10 round 2.
    /// Round 31: natural hair colors follow the skin - a mid or a dark skin (round 32c: per sex, ScConfig.SurvivorMidSkinsMale
    /// ... SurvivorDarkSkinsFemale) rolls only its group's natural colors (NaturalPick), gray and white at their share of all
    /// natural colors on every skin, and a stored look with a natural color its skin no longer allows is given an allowed one
    /// of the same age as it is validated (FixHairColor, as P2's FixHair); dyed colors and creator faces are left be.
    /// Round 32c (F32): with Vanity Vault the face variant's race (FaceRace: 1-4 White, 5-8 Native, 9-12 Black, 13-16 Asian)
    /// narrows the hair group too (the darker of face and tone: AllowedHairColors), a new survivor gets its face first and a
    /// tone that suits it (Roll, TonesForFace), and sc look &lt;x&gt; tone re-tones one survivor on request (SuitedTone). A
    /// stored look's race is never changed by itself, nor its variant but in one case (round 33a, FixVariant: a race the game
    /// lists this session without that face, its assets missing - never a race the game does not list).
    /// </summary>
    public static class ScLooks
    {
        private static readonly string[] SlotSuffix = { "Helmet", "Outfit", "Gloves", "Boots" };
        /// <summary>The body armor slot, the one a survivor should never turn up without.</summary>
        private const int ChestSlot = 1;

        /// <summary>Consumed by the next player-body entity that initialises (set right before EntityFactory.CreateEntity).</summary>
        public static Look Pending;
        /// <summary>Round 31: the name of the known survivor whose look Pending is (ScSpawn.Create, ScRunners), for the hair color fix's log line; null for a stranger.</summary>
        public static string PendingName;
        /// <summary>
        /// Looks of survivors that have no registry record (yet), by entity id. Session only - round lk1: ScLookKeep keeps those of
        /// the bodies the world saves with the save.
        /// </summary>
        private static readonly Dictionary<int, Look> session = new Dictionary<int, Look>();
        /// <summary>The entity class each session look was rolled for (an id can be reused by a stranger).</summary>
        private static readonly Dictionary<int, string> sessionClass = new Dictionary<int, string>();
        /// <summary>Where ForEntity found each body's look (pending / member / prospect / session / roll), for sc xnpc. Session only.</summary>
        private static readonly Dictionary<int, string> sessionSource = new Dictionary<int, string>();
        private static bool catalogueReady;
        // fallback catalogue (what 3.2 ships) when the game's SDCS data cannot be read
        private static readonly string[] FallbackRaces = { "White", "Black", "Asian", "Native" };
        private static readonly string[] FallbackHairs = { "afro_curly", "buzzcut", "comb_over", "cornrows", "dreads", "flattop_fro", "midpart_karen_messy", "midpart_long", "midpart_mid", "midpart_short", "midpart_shoulder", "mohawk", "pixie_cut", "ponytail", "sidepart_long", "sidepart_mid", "sidepart_short", "slicked_back", "slicked_back_long", "small_fro" };
        private static readonly string[] FallbackHairColors = { "01 Blond", "02 Dark Blond", "03 LightBrown", "04 Brown", "05 DarkBrown", "06 Black", "07 Gray", "08 White", "09 Red", "10 Red 1" };
        private static readonly string[] FallbackEyes = { "Blue01", "Blue03", "Blue05", "Brown01", "Brown02", "Brown05", "Brown07", "Gray02", "Green01", "Green05", "Hazel01", "Hazel03" };
        private static readonly string[] FallbackFacial = { "1", "2", "3", "4", "5" };

        public static void Reset()
        {
            Pending = null;
            PendingName = null;
            session.Clear();
            sessionClass.Clear();
            sessionSource.Clear();
            partsExist.Clear();
            warnedNoDefault = false;
            catalogueReady = false;
            maleHairLogged = false;     // round HS1: the long styles' line again in the next world
#if SC_V34
            pendingFaces.Clear();
#endif
            ResetNet();     // round MP1: the looks this machine was sent or sent, and its open questions
            ScLookKeep.Reset();     // round lk1: its timers and listener (the kept looks are the registry's)
        }

        /// <summary>Forgets a despawned/purged survivor's session look (entity ids are recycled).</summary>
        public static void Forget(int entityId)
        {
            session.Remove(entityId);
            sessionClass.Remove(entityId);
            sessionSource.Remove(entityId);
            sentLook.Remove(entityId);                 // round MP1: the look the clients were last sent for that body
            ScVanity.Forget(entityId);                 // a paint still waiting for the body to show
            ScTeam.Forget(entityId);                   // its team-strength verdict (round tm1)
            ScRetreat.Forget(entityId);                // its retreat state (round rt1)
            ScPosture.Forget(entityId);                // its posture and hand clock (round k4)
            ScInvestigate.Forget(entityId);            // its intruder answer (round k4)
            ScMedic.Forget(entityId);                 // its medic clocks, wait and regeneration (round k2; not a use in progress)
            ScSafeRoom.Forget(entityId);              // round hr1: its cached safe-room verdict
            ScHealBackOff.Forget(entityId);           // round hr1 (re-check): its heal-walk state and gap verdict
#if SC_V34
            pendingFaces.Remove(entityId);             // a creator face still waiting for the body's next frame (X17)
            ScWardrobe.Forget(entityId);               // her pre-wardrobe gear snapshot (round n05)
            ScSleep.Forget(entityId);                  // the night lease SC holds on that body (round n06)
            ScPatients.Forget(entityId);               // round FA2b: her bed as a patient, her round as a medic (nothing saved)
            ScReach.Forget(entityId);                  // its melee-unreachable mark history (round n08)
            ScRoute.ForgetBody(entityId);              // round PF1 review fix 5: a walk's wait, notes (FX10: the day's too)
#endif
        }

        /// <summary>Where the body's look came from when its model was built (pending / member / prospect / session / roll), or "-".</summary>
        public static string SourceOf(int entityId)
        {
            string s;
            return sessionSource.TryGetValue(entityId, out s) ? s : "-";
        }

        // ---- classes ----

        /// <summary>The highest weapon tier a stranger should carry at this gamestage (mirrors the spawn groups).</summary>
        public static int MaxTierFor(int gamestage)
        {
            return gamestage < 50 ? 0 : (gamestage < 100 ? 1 : 2);
        }

        public static bool ClassIsMale(string cls)
        {
            return string.IsNullOrEmpty(cls) || cls.IndexOf("Female", StringComparison.OrdinalIgnoreCase) < 0;
        }

        /// <summary>
        /// A loaded NPC that wears a look of ours: one of our XNPC bodies (ScXnpc.IsBody - a survivor class the community
        /// owns, or a raider), never the player, never XNPC's other classes.
        /// </summary>
        public static bool IsSurvivor(Entity e)
        {
            return ScXnpc.IsBody(e);
        }

        // ---- resolution for the body build (Patches_Xnpc X1) ----

        /// <summary>
        /// The look for an entity that is initialising its player body: the pending spawn look, else the
        /// registry record (reloads), else what this session rolled for it, else (round lk1) the look ScLookKeep kept with the
        /// save for a body with no record, else a fresh roll (a raider's clothes from RaiderGearSets).
        /// Round MP1: a client's copy (isEntityRemote) takes the look the server sent for it (OnLookReceived); without one -
        /// or with one only from an earlier copy of the body - the server is asked (AskFor), and until its answer the copy
        /// wears a placeholder: this machine's earlier look for the id, else a roll, as before MP1 (no paints: ScVanity rolls
        /// on the server only). The registry is never loaded on a client, so nothing else changes there.
        /// </summary>
        public static Look ForEntity(Entity e)
        {
            Look look = null;
            string source = "roll";
            string name = null;     // round 31: whose look it is, for the hair color fix's log line (null: the body's own name)
            try
            {
                string cls = e != null ? ScCommunity.ClassName(e as EntityAlive) : "";
                if (Pending != null) { look = Pending; name = PendingName; Pending = null; PendingName = null; source = "pending"; }
                // round MP1: a client's copy - the server's look first (fresh: sent for this copy, nothing to ask)
                bool remote = e != null && e.isEntityRemote;
                bool fresh = false;
                if (look == null && remote)
                {
                    string from;
                    look = ReceivedFor(e, out fresh, out from);
                    if (look != null) source = "server:" + from + (fresh ? "" : " (an earlier copy's)");
                }
                if (remote && !fresh) AskFor(e.entityId);
                if (look == null && e != null)
                {
                    // round MP1: the real registry only - a client's copy is the server's records (and Validate below edits the look
                    // in place); a client keeps building bodies as before until the looks travel (NetPackageScLook)
                    Member m = ScRegistry.Loaded ? ScRegistry.GetMember(e.entityId) : null;
                    if (m != null && m.Look != null && (string.IsNullOrEmpty(m.Class) || string.Equals(m.Class, cls, StringComparison.OrdinalIgnoreCase))) { look = m.Look; name = m.Name; source = "member"; }
                    if (look == null)
                    {
                        Prospect p = ScRegistry.Loaded ? ScRegistry.GetProspect(e.entityId) : null;     // round MP1: as above
                        if (p != null && p.Look != null && (string.IsNullOrEmpty(p.Class) || string.Equals(p.Class, cls, StringComparison.OrdinalIgnoreCase))) { look = p.Look; name = p.Name; source = "prospect"; }
                    }
                    if (look == null && session.TryGetValue(e.entityId, out look))
                    {
                        source = "session";
                        string was;
                        if (sessionClass.TryGetValue(e.entityId, out was) && !string.Equals(was, cls, StringComparison.OrdinalIgnoreCase)) look = null;   // recycled id
                    }
                    // round lk1: a body the world saved with no record of SC's (an 0-XNPCCore hire, a stranger with a grudge, a console
                    // spawn) wears the look it was kept with (ScLookKeep) - before this round it rolled a new one at every load.
                    // The real registry only, as the records above
                    if (look == null && ScRegistry.Loaded)
                    {
                        look = ScLookKeep.Find(e.entityId, cls);
                        if (look != null) source = "kept";
                    }
                }
                if (look == null)
                {
                    source = remote ? "placeholder" : "roll";      // round MP1: a client's roll stands in until the server's look comes
                    World w = ScCommunity.World;
                    // round lk1: the roll is seeded by the body's entity id (LookSeed), which its save keeps: rolled again for the
                    // same body - its kept look lost - it comes out the same while the config and the installed packs are unchanged
                    GameRandom seeded = null;
                    try
                    {
                        if (e != null && GameRandomManager.Instance != null) seeded = GameRandomManager.Instance.CreateGameRandom(LookSeed(w, e.entityId));
                        look = Roll(ClassIsMale(cls), seeded ?? (w != null ? w.GetGameRandom() : null), true, ScXnpc.IsRaiderClass(cls), ScLoadout.TierCap(cls));
                    }
                    finally
                    {
                        if (seeded != null) GameRandomManager.Instance.FreeGameRandom(seeded);
                    }
                }
                if (remote && source.StartsWith("server:", StringComparison.Ordinal)) Patches_Xnpc.Count("mp1-look-built-from-server");
                else if (remote) Patches_Xnpc.Count("mp1-look-built-placeholder");
                ScClassic.OnBody(look, e, cls);      // round CC1: an outfit of garments for one who has none (host)
                Validate(look, e, name);    // P2's hair and round 31's hair color fixes land here, before the body is built (X1)
                if (e != null) { session[e.entityId] = look; sessionClass[e.entityId] = cls; sessionSource[e.entityId] = source; }
            }
            catch (Exception ex)
            {
                ScLog.Once("looks-for-entity", ex);
                if (look == null) look = new Look();
            }
            return look;
        }

        /// <summary>
        /// Round lk1: the seed of a body's own roll (ForEntity) - its entity id and the world's seed, FNV-mixed as ScLoadout's
        /// weapon seed is, with a salt of its own. The same body rolls the same look again, so one whose kept look (ScLookKeep) was
        /// lost - a crash between its chunk's save and the registry's, a registry read back from its .bak - comes back as it was,
        /// while the config and the installed packs are the same. (WorldTimeBorn, the weapons' second half, is read only after
        /// the body is built.)
        /// </summary>
        internal static int LookSeed(World w, int entityId)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                h = (h ^ (uint)entityId) * 1099511628211UL;
                h = (h ^ (uint)(w != null ? w.Seed : 0)) * 1099511628211UL;
                h = (h ^ 0x5C100Bu) * 1099511628211UL;      // "look": never the weapons' stream
                return (int)(h ^ (h >> 32));
            }
        }

        /// <summary>The look this NPC is wearing (null for pack NPCs with their own mesh).</summary>
        public static Look Get(EntityAlive npc)
        {
            if (npc == null) return null;
            Look l;
            if (session.TryGetValue(npc.entityId, out l)) return l;
            if (!ScRegistry.Loaded) return null;         // round MP1: a client's copy is not this machine's bodies (as ForEntity)
            Member m = ScRegistry.GetMember(npc.entityId);
            if (m != null && m.Look != null) return m.Look;
            Prospect p = ScRegistry.GetProspect(npc.entityId);
            if (p != null && p.Look != null) return p.Look;
            return null;
        }

        public static void Remember(int entityId, Look look)
        {
            if (look != null) session[entityId] = look;
        }

        /// <summary>
        /// Round lk1: the look this body wears this session (ForEntity's, a creator face, sc look / gear / paint, a wardrobe pick),
        /// when it was given for this class; else null. ScLookKeep keeps it with the save for a body that has no record of SC's.
        /// </summary>
        internal static Look SessionLook(int entityId, string cls)
        {
            Look l;
            if (!session.TryGetValue(entityId, out l) || l == null) return null;
            string was;
            if (sessionClass.TryGetValue(entityId, out was) && !string.Equals(was, cls, StringComparison.OrdinalIgnoreCase)) return null;   // recycled id
            return l;
        }
#if SC_V34

        // ---- 0-XNPCCore 3.4's character-creator faces (Patches_Xnpc X17, decision D4) ----

        /// <summary>Bodies whose adopted creator face waits for their controller's next frame (X7 builds it).</summary>
        private static readonly HashSet<int> pendingFaces = new HashSet<int>();

        /// <summary>
        /// Why this body may not take a creator face, or null when it may: a fresh body - a survivor (never a raider) whose
        /// look ForEntity has just rolled ("roll"), with no member or prospect record, not one of the community's (sc_member,
        /// a stand-in) and not one of an enclave's people. Every other body wears a look SC stores and restores (a member's,
        /// a prospect's, a recruit's or a stand-in's pending look, an enclave person's, this session's) - never replaced.
        /// </summary>
        public static string CustomFaceRefusal(EntityAlive npc)
        {
            if (npc == null || !ScXnpc.IsSurvivorBody(npc)) return "not a survivor body of ours";
            // round MP1: a client's copy wears the server's look (the registry is empty here, so the tests below would let
            // any copy take a face only this machine would see). A creator face is the server's to give; it arrives with
            // the server's look like any other change. The received data names what that look is.
            if (npc.isEntityRemote) return ClientFaceRefusal(npc.entityId);
            if (ScRegistry.GetMember(npc.entityId) != null) return "a member";
            if (ScRegistry.GetProspect(npc.entityId) != null) return "a prospect";
            if (ScXnpc.IsCommunity(npc)) return "one of the community (or a stand-in)";
            if (ScEnclavePeople.IsEnclaveNpc(npc)) return "one of an enclave's people";
            string source = SourceOf(npc.entityId);
            return source == "roll" ? null : "its look is SC's (" + source + ")";
        }

        /// <summary>
        /// A fresh body takes a character-creator face (X17): the archetype 0-XNPCCore built from the character's picks
        /// replaces the face of its look - race, variant, hair and color, facial hair, eyes - and keeps SC's clothes. It is
        /// this body's look from now on (the session look, so a recruit's record stores the face it is seen with), and the
        /// body is rebuilt on its controller's next frame (ApplyPendingFace), as 0-XNPCCore defers its own.
        /// </summary>
        public static bool AdoptFace(EntityAlive npc, Archetype a)
        {
            if (npc == null || a == null || !ScXnpc.IsBody(npc)) return false;
            Look cur = Get(npc);
            Look l = cur != null ? cur.Clone() : new Look();
            l.Race = string.IsNullOrEmpty(a.Race) ? l.Race : a.Race;
            l.Variant = a.Variant > 0 ? a.Variant : l.Variant;
            l.Hair = a.Hair ?? "";
            l.HairColor = a.HairColor ?? "";
            l.Mustache = a.MustacheName ?? "";
            l.Chops = a.ChopsName ?? "";
            l.Beard = a.BeardName ?? "";
            l.Eyes = string.IsNullOrEmpty(a.EyeColorName) ? l.Eyes : a.EyeColorName;
            l.CreatorFace = true;   // round 31: the creator's hair color is theirs, never corrected for the skin
            l.Validated = false;
            Validate(l);
            session[npc.entityId] = l;
            sessionClass[npc.entityId] = ScCommunity.ClassName(npc);
            sessionSource[npc.entityId] = "creator face";
            pendingFaces.Add(npc.entityId);
            return true;
        }

        /// <summary>X7, every frame for each of our bodies: builds a creator face AdoptFace left for this one (once).</summary>
        public static void ApplyPendingFace(EntityAlive npc)
        {
            if (pendingFaces.Count == 0 || npc == null || !pendingFaces.Remove(npc.entityId)) return;
            Look l;
            if (session.TryGetValue(npc.entityId, out l) && l != null) Apply(npc, l);
        }
#endif

        // ---- rolling ----

        private static void EnsureCatalogue()
        {
            if (catalogueReady) return;
            try
            {
                if (SDCSDataUtils.GetRaceList(true).Count == 0) SDCSDataUtils.SetupData();   // the character creator loads it lazily
                catalogueReady = SDCSDataUtils.GetRaceList(true).Count > 0;                // else retry next roll (fallback lists meanwhile)
            }
            catch (Exception e) { ScLog.Once("looks-catalogue", e); }
        }

        private static string Pick(GameRandom rnd, List<string> list, string[] fallback)
        {
            if (list == null || list.Count == 0)
            {
                if (fallback == null || fallback.Length == 0) return "";
                return fallback[rnd != null ? rnd.RandomRange(0, fallback.Length) : 0];
            }
            return list[rnd != null ? rnd.RandomRange(0, list.Count) : 0];
        }

        /// <summary>A face variant from the game's list (1-4 when it cannot be read), at least 1.</summary>
        private static int PickVariant(GameRandom rnd, List<string> variants)
        {
            int v;
            string vs = Pick(rnd, variants, new[] { "1", "2", "3", "4" });
            return int.TryParse(vs, out v) ? Math.Max(1, v) : 1;
        }

        /// <summary>P2: FallbackHairs without the styles men are not given (SurvivorExcludeHairsMale, SurvivorExcludeHairs).</summary>
        private static string[] MaleFallbackHairs()
        {
            var l = Allowed(Allowed(new List<string>(FallbackHairs), ScConfig.SurvivorExcludeHairs), ScConfig.SurvivorExcludeHairsMale);
            return l != null && l.Count > 0 ? l.ToArray() : FallbackHairs;
        }

        /// <summary>
        /// Round HS1: a man's styles for a new pick - pool less SurvivorNoRollHairsMale (Vanity Vault's ponytails and
        /// pigtails by default). Should that leave nothing, pool as it is (a man still gets a style).
        /// </summary>
        private static List<string> MaleNewPickPool(List<string> pool)
        {
            List<string> l = Allowed(pool, ScConfig.SurvivorNoRollHairsMale);
            return l != null && l.Count > 0 ? l : pool;
        }

        /// <summary>
        /// Round HS1, pure: one hairstyle of pool for a man, from one uniform number u in [0, 1). The styles on longList (the
        /// long and tied ones, ScConfig.Listed: a trailing '*' a prefix) share the chance between them, the others the rest,
        /// each evenly within its part - u below chance picks in the long part, u above it in the other. A pool with only one
        /// kind picks evenly from it, whatever the chance (with no long style that is the same even pick as before). Null or
        /// empty pool: "".
        /// </summary>
        internal static string PickMaleHair(float u, IList<string> pool, List<string> longList, float chance)
        {
            if (pool == null || pool.Count == 0) return "";
            var longs = new List<string>();
            var others = new List<string>();
            for (int i = 0; i < pool.Count; i++) (ScConfig.Listed(longList, pool[i]) ? longs : others).Add(pool[i]);
            if (u < 0f || float.IsNaN(u)) u = 0f;
            if (u >= 1f) u = 0.9999999f;
            if (chance < 0f || float.IsNaN(chance)) chance = 0f;
            if (chance > 1f) chance = 1f;
            if (longs.Count == 0) return Nth(others, u);
            if (others.Count == 0) return Nth(longs, u);
            if (u < chance) return Nth(longs, u / chance);
            return Nth(others, (u - chance) / (1f - chance));
        }

        /// <summary>The item of list at the fraction u in [0, 1) (clamped to the last one).</summary>
        private static string Nth(List<string> list, float u)
        {
            int i = (int)(u * list.Count);
            return list[Math.Max(0, Math.Min(list.Count - 1, i))];
        }

        /// <summary>Round HS1: true once the men's long styles (what MaleLongHairChance covers) are logged this session.</summary>
        private static bool maleHairLogged;

        /// <summary>Round HS1 (review L2): set while sc look sim rolls, so only a real roll logs the long styles.</summary>
        [ThreadStatic] private static bool simulating;

        /// <summary>
        /// Round HS1: a new man's hairstyle from his allowed styles (Roll: less the no-roll ones) at u - PickMaleHair with
        /// today's SurvivorLongHairsMale and MaleLongHairChance. The first real one of a session (not sc look sim's) logs which
        /// of the game's styles count as long.
        /// </summary>
        private static string MaleHair(float u, List<string> pool)
        {
            if (!maleHairLogged && !simulating && pool != null && pool.Count > 0)
            {
                maleHairLogged = true;
                var longs = pool.FindAll(h => ScConfig.Listed(ScConfig.SurvivorLongHairsMale, h));
                ScLog.Out("looks: men's long styles " + longs.Count + " of " + pool.Count + " (" + (longs.Count > 0 ? string.Join(", ", longs.ToArray()) : "none")
                          + "), together at MaleLongHairChance " + ScConfig.MaleLongHairChance.ToString("0.###", CultureInfo.InvariantCulture)
                          + " of the men with hair; the other " + (pool.Count - longs.Count) + " share the rest");
            }
            return PickMaleHair(u, pool, ScConfig.SurvivorLongHairsMale, ScConfig.MaleLongHairChance);
        }

        /// <summary>
        /// P2: a man's stored hair that is now excluded (SurvivorExcludeHairsMale) is swapped for an allowed one, picked from
        /// the look's own other parts so the same person gets the same new hair on every load (and keeps it once saved).
        /// Round tw2: the same for anyone's stored hair on SurvivorExcludeHairs (it used to keep only new survivors from
        /// rolling one, so Alex, met before, kept Vanity Vault's anime cut); a woman's new hair comes from the women's list.
        /// Round HS1: a man's new hair takes the long styles at MaleLongHairChance, as a new man's does, and is never one of
        /// SurvivorNoRollHairsMale (a replacement is a new pick). Whether a stored hair is replaced still depends on the two
        /// exclude lists only: a stored hair that is merely long or on the no-roll list is never changed.
        /// </summary>
        private static void FixHair(Look look)
        {
            if (look == null || string.IsNullOrEmpty(look.Hair)) return;
            // the tw2 review's L4: a creator face is the player's own design (FixVariant and FixHairColor leave it be too) -
            // only P2's men's list still applies to it, as before
            bool all = !look.CreatorFace && ScConfig.Listed(ScConfig.SurvivorExcludeHairs, look.Hair);
            bool men = look.Male && ScConfig.Listed(ScConfig.SurvivorExcludeHairsMale, look.Hair);
            if (!all && !men) return;
            EnsureCatalogue();      // the tw2 review's L1: the full hair list, not the fallback, when this is the session's first look
            List<string> ok = null;
            try
            {
                ok = Allowed(SDCSDataUtils.GetHairNames(look.Male, SDCSDataUtils.HairTypes.Hair), ScConfig.SurvivorExcludeHairs);
                if (look.Male) ok = Allowed(ok, ScConfig.SurvivorExcludeHairsMale);
            }
            catch (Exception e) { ScLog.Once("looks-hair-list", e); }
            List<string> pool = ok != null && ok.Count > 0 ? ok : Allowed(new List<string>(FallbackHairs), ScConfig.SurvivorExcludeHairs);
            if (look.Male && (ok == null || ok.Count == 0)) pool = Allowed(pool, ScConfig.SurvivorExcludeHairsMale);
            if (look.Male) pool = MaleNewPickPool(pool);       // round HS1: never a no-roll style in its place
            // the review's nit: with everything excluded (a lone *) there is nothing to swap to - the look stays as it is rather
            // than trading one excluded style for another every session
            if (pool == null || pool.Count == 0) return;
            string seed = (look.Race ?? "") + "|" + look.Variant + "|" + (look.HairColor ?? "") + "|" + (look.Eyes ?? "") + "|" + (look.Beard ?? "");
            int h = seed.GetStableHashCode();
            string was = look.Hair;
            // round HS1: a man's new style is picked as a new man's is (PickMaleHair: the long ones together at
            // MaleLongHairChance), at a number from the same stable seed, so he too gets the same one on every load
            if (look.Male) look.Hair = PickMaleHair(((("hs1|" + seed).GetStableHashCode() & 0x7fffffff) % 1000000) / 1000000f, pool,
                                                    ScConfig.SurvivorLongHairsMale, ScConfig.MaleLongHairChance);
            else look.Hair = pool[(h & 0x7fffffff) % pool.Count];
            ScLog.Out("look: hair " + was + " is no longer given to " + (all ? "survivors" : "men") + " - " + look.Hair + " instead");
        }

        /// <summary>A new list of the names not on the exclude list (null in, null out - Pick then uses its fallback).</summary>
        private static List<string> Allowed(List<string> names, List<string> exclude)
        {
            if (names == null) return null;
            var keep = new List<string>(names.Count);
            for (int i = 0; i < names.Count; i++) if (!ScConfig.Listed(exclude, names[i])) keep.Add(names[i]);
            return keep;
        }

        private static float Chance(GameRandom rnd)
        {
            return rnd != null ? rnd.RandomFloat : UnityEngine.Random.value;
        }

        /// <summary>
        /// A random face and hair (and a set of clothes when asked - a raider's from RaiderGearSets) for the given sex. band
        /// is the NPC's effective tier (ScLoadout.TierCap, as for its weapons): it weights the armor and sets its quality;
        /// -1 when unknown. Round 32c: with Vanity Vault's tones (the game's race list holds names that are not the four
        /// races) the face variant is picked first and the tone from its face race's SurvivorTonesByFace set (less
        /// SurvivorExcludeSkins, only tones the game has); no set for the face: the tone from every skin, logged once. Without
        /// them (or with SurvivorTonesByFace empty) the race and then its variant, as before. Round 33a (round 32 review L3):
        /// whichever way, the face is one the chosen race has (GetVariantList for that race and sex) - with Vanity Vault always
        /// (1-16 for every tone, nothing changes); another race mod's race with fewer faces gets one of its own.
        /// </summary>
        public static Look Roll(bool male, GameRandom rnd, bool withGear, bool raider = false, int band = -1)
        {
            var look = new Look { Male = male };
            try
            {
                ScConfig.EnsureParsed();
                EnsureCatalogue();
                List<string> races = null, variants = null, hairs = null, eyes = null, must = null, chops = null, beards = null;
                List<string> colors = null;
                bool variantSet = false;
                try
                {
                    // the exclude lists (SurvivorExclude*) filter copies: GetEyeColorNames hands out the live static list
                    races = Allowed(SDCSDataUtils.GetRaceList(male), ScConfig.SurvivorExcludeSkins);
                    if (HasTone(races) && ScConfig.SurvivorTonesByFace.Count > 0)
                    {
                        // round 32c: Vanity Vault's tones (its GetRaceList postfix replaces the four races with them - the
                        // list SC has always rolled from, so its tones are how SC tells Vanity Vault is there). The face
                        // first (its GetVariantList postfix: 1-16 whatever the tone), then a tone that suits the face's race
                        variants = SDCSDataUtils.GetVariantList(male, races[0]);
                        look.Variant = PickVariant(rnd, variants);
                        variantSet = true;
                        List<string> tones = TonesForFace(look.Variant, races);
                        if (tones != null && tones.Count > 0) look.Race = Pick(rnd, tones, null);
                        else
                        {
                            // no set for this face (a variant outside 1-16, or the set left empty): the old independent pick
                            string face = FaceRace(look.Variant);
                            ScLog.Once("looks-facetones-" + (face ?? "none"), "looks: " + (face == null ? "face variant " + look.Variant + " has no face race (1-16)"
                                       : "SurvivorTonesByFace leaves no tone of the game's for " + face + " faces")
                                       + " - its tone is picked from every skin, as before round 32c");
                            look.Race = Pick(rnd, races, FallbackRaces);
                        }
                        // round 33a (round 32 review L3): the face must be one the chosen race has. Vanity Vault gives every tone
                        // 1-16, so the face picked first stays; another race mod's races (also "tones" to HasTone) may have
                        // fewer faces than races[0], whose list the face came from: then one of the chosen race's own
                        List<string> own = SDCSDataUtils.GetVariantList(male, look.Race);
                        if (!HasVariant(own, look.Variant))
                        {
                            ScLog.OnceOut("looks-face-not-in-race-" + (male ? "M-" : "F-") + look.Race, "looks: race " + look.Race + " (" + (male ? "men" : "women")
                                          + ") has no face " + look.Variant + " (its faces: " + VariantsText(own) + ") - a new survivor of that race gets one of its own");
                            look.Variant = PickVariant(rnd, own);
                            variants = own;
                        }
                    }
                    else
                    {
                        // vanilla's four races (no Vanity Vault), or SurvivorTonesByFace empty: the race, then its variants
                        look.Race = Pick(rnd, races, FallbackRaces);
                        variants = SDCSDataUtils.GetVariantList(male, look.Race);
                        look.Variant = PickVariant(rnd, variants);
                        variantSet = true;
                    }
                    hairs = Allowed(SDCSDataUtils.GetHairNames(male, SDCSDataUtils.HairTypes.Hair), ScConfig.SurvivorExcludeHairs);
                    if (male) hairs = Allowed(hairs, ScConfig.SurvivorExcludeHairsMale);   // P2: no clearly female styles on men
                    if (male) hairs = Allowed(hairs, ScConfig.SurvivorNoRollHairsMale);    // HS1: no new ponytails/pigtails
                    eyes = Allowed(SDCSDataUtils.GetEyeColorNames(), ScConfig.SurvivorExcludeEyes);
                    colors = new List<string>();
                    foreach (var hc in SDCSDataUtils.GetHairColorNames()) if (!string.IsNullOrEmpty(hc.PrefabName)) colors.Add(hc.PrefabName);
                    // dyed colors are rare, rarer still on men: pick from the dyed or the natural ones (the natural
                    // ones also when no dyed color is left to pick). Round 31: the natural ones the rolled skin allows
                    // (NaturalPick: a mid or a dark skin's group list), gray and white at today's share; a dyed color is
                    // open to every skin. Round 32c: the group is the darker of the face's and the tone's (for this sex)
                    bool dyed = Chance(rnd) < (male ? ScConfig.SurvivorDyedHairChanceMale : ScConfig.SurvivorDyedHairChanceFemale);
                    List<string> all = colors;
                    colors = dyed ? all.FindAll(c => ScConfig.Listed(ScConfig.SurvivorDyedHairColors, c)) : null;
                    if (colors == null || colors.Count == 0) colors = NaturalPick(look.Race, look.Variant, male, Allowed(all, ScConfig.SurvivorDyedHairColors), rnd);
                    if (male)
                    {
                        must = SDCSDataUtils.GetHairNames(true, SDCSDataUtils.HairTypes.Mustache);
                        chops = SDCSDataUtils.GetHairNames(true, SDCSDataUtils.HairTypes.Chops);
                        beards = SDCSDataUtils.GetHairNames(true, SDCSDataUtils.HairTypes.Beard);
                    }
                }
                catch (Exception e) { ScLog.Once("looks-sdcsdata", e); }
                if (string.IsNullOrEmpty(look.Race)) look.Race = Pick(rnd, null, FallbackRaces);
                if (!variantSet) look.Variant = PickVariant(rnd, variants);     // the game's lists unreadable: 1-4
                // round HS1: a man's hair by PickMaleHair - the long styles (SurvivorLongHairsMale) together at
                // MaleLongHairChance. One draw, as Pick's, so every later pick of the roll (color, eyes, facial hair, clothes,
                // paints) stays as it was. Bald by sex: SurvivorBaldChance for men, SurvivorBaldChanceFemale for women (a woman
                // who rolled bald before now may get hair - one draw more, so her later picks differ)
                if (Chance(rnd) < (male ? ScConfig.SurvivorBaldChance : ScConfig.SurvivorBaldChanceFemale)) look.Hair = "";
                else if (male)
                    look.Hair = MaleHair(Chance(rnd), hairs != null && hairs.Count > 0 ? hairs
                                                      : MaleNewPickPool(new List<string>(MaleFallbackHairs())));
                else look.Hair = Pick(rnd, hairs, FallbackHairs);
                // the game's list unreadable: the fallback's natural colors, filtered for the skin (and face) as well (round 31)
                look.HairColor = colors != null && colors.Count > 0 ? Pick(rnd, colors, null) : Pick(rnd, null, NaturalFallback(look.Race, look.Variant, male, rnd));
                look.Eyes = Pick(rnd, eyes, FallbackEyes);
                if (male)
                {
                    look.Mustache = Chance(rnd) < ScConfig.SurvivorFacialHairChance ? Pick(rnd, must, FallbackFacial) : "";
                    look.Chops = Chance(rnd) < ScConfig.SurvivorFacialHairChance * 0.5f ? Pick(rnd, chops, FallbackFacial) : "";
                    look.Beard = Chance(rnd) < ScConfig.SurvivorFacialHairChance ? Pick(rnd, beards, FallbackFacial) : "";
                }
                if (withGear) RollGear(look, rnd, raider, band);
                ScVanity.Roll(look, rnd, raider);   // Vanity Vault paints and tattoos (host only; none without it)
            }
            catch (Exception e)
            {
                ScLog.Once("looks-roll", e);
            }
            return look;
        }

        /// <summary>The item name of one piece of a vanilla armor set ("Raider", slot 0 -> armorRaiderHelmet).</summary>
        public static string SetItem(string set, int slot)
        {
            if (string.IsNullOrEmpty(set) || slot < 0 || slot > 3) return "";
            string name = "armor" + set + SlotSuffix[slot];
            return ItemClass.GetItemClass(name, true) != null ? name : "";
        }

        /// <summary>
        /// Clothes for an NPC of this effective band (ScLoadout.TierCap; -1 = unknown). With SurvivorOutfitShare
        /// (RaiderOutfitShare for a raider) a whole mod outfit (Outfits) when one fits its sex, side and band - its pieces
        /// only ever swap with another outfit of its mix group, never with vanilla pieces, which clip. Otherwise the
        /// config's armor sets: one main set picked by weight (GearSetTiers x GearTierWeights: lighter sets likelier early,
        /// heavier ones later, nothing ruled out), each piece present with SurvivorGearPieceChance and swapped for another
        /// set's piece with SurvivorGearMixChance (a scavenged look). The body armor is the exception - at a piece chance
        /// of 0.8 one survivor in five turned up bare-chested, which reads as a missing mesh rather than as scavenging, so
        /// that slot ignores the chance (SurvivorGearAlwaysChest). A raider's sets are RaiderGearSets (M10-D7;
        /// SurvivorGearSets when that is empty), with the same chances. Quality from GearQualityByTier for the band, never above
        /// 5 (round GE1, ScGearQuality.Cap: a range up to 6 in the config gives a 5 instead).
        /// Round PT1: one thing is ruled out - a set (and a swapped-in piece) of a class below its OutfitClassMinTier tier, so no
        /// heavy set at T1 by default.
        /// </summary>
        public static void RollGear(Look look, GameRandom rnd, bool raider = false, int band = -1)
        {
            for (int i = 0; i < Look.Places; i++) { look.Gear[i] = ""; look.Quality[i] = 1; }
            look.Classic = false;                             // round CC1: garments come with the body (ScClassic.OnBody)
            int qMin, qMax;
            ScConfig.GearQuality(band, out qMin, out qMax);
            if (RollOutfit(look, rnd, raider, band, qMin, qMax)) return;
            var sets = ScConfig.GearSetsFor(raider);
            if (sets.Count == 0) return;
            string main = PickSet(sets, band, rnd);
            if (main == null)                             // round PT1: no set this band may wear (OutfitClassMinTier)
            {
                ScLog.Once("gear-no-set-for-tier-" + band, "config OutfitClassMinTier rules out every armor set in " + (raider && ScConfig.RaiderGearSets.Count > 0 ? "RaiderGearSets" : "SurvivorGearSets")
                           + " for T" + (band + 1) + " (each set's class from GearSetTiers) - those NPCs get no armor; lower the tier for a class the list has (round PT1)");
                return;
            }
            for (int slot = 0; slot < 4; slot++)
            {
                bool must = slot == ChestSlot && ScConfig.SurvivorGearAlwaysChest;
                if (!must && Chance(rnd) >= ScConfig.SurvivorGearPieceChance) continue;
                string set = main;
                if (sets.Count > 1 && Chance(rnd) < ScConfig.SurvivorGearMixChance) set = PickSet(sets, band, rnd) ?? main;
                string item = SetItem(set, slot);
                if (item.Length == 0) item = SetItem(main, slot);
                // a required piece takes whichever set has one rather than leaving the slot bare (round PT1: a set this band
                // may wear - OutfitClassMinTier - so a T1's swapped-in piece is never a heavy set's)
                for (int i = 0; must && item.Length == 0 && i < sets.Count; i++)
                    if (ScConfig.GearSetAllowed(sets[i], band)) item = SetItem(sets[i], slot);
                if (item.Length == 0) continue;
                look.Gear[slot] = item;
                look.Quality[slot] = ScGearQuality.Cap(rnd != null ? rnd.RandomRange(qMin, qMax + 1) : qMin, "armor piece");   // round GE1: never 6
            }
        }

        /// <summary>
        /// One vanilla armor set by weight for this band (all alike when the band is unknown or nothing weighs anything).
        /// Round PT1: only a set the band may wear (OutfitClassMinTier); null when there is none.
        /// </summary>
        private static string PickSet(List<string> sets, int band, GameRandom rnd)
        {
            float total = 0f;
            foreach (string s in sets) total += ScConfig.GearSetWeight(s, band);
            if (total <= 0f)
            {
                List<string> ok = sets.FindAll(s => ScConfig.GearSetAllowed(s, band));
                return ok.Count == 0 ? null : ok[rnd != null ? rnd.RandomRange(0, ok.Count) : 0];
            }
            float r = Chance(rnd) * total;
            string last = null;
            foreach (string s in sets)
            {
                float w = ScConfig.GearSetWeight(s, band);
                if (w <= 0f) continue;
                last = s;
                if (r < w) return s;
                r -= w;
            }
            return last;
        }

        // ---- mod outfits (ScConfig.Outfits) ----

        /// <summary>An item that exists in this game (a mod outfit's pack is installed).</summary>
        private static bool Has(string item)
        {
            return !string.IsNullOrEmpty(item) && ItemClass.GetItemClass(item, true) != null;
        }

        private static bool SexFits(int sex, bool male)
        {
            return sex == 0 || (sex == 1) == male;
        }

        /// <summary>
        /// Installed (its body armor exists), weighted, and right for this sex, side and band (-1: any band). Round PT1: and its
        /// armor class allowed at this band (OutfitClassMinTier: no heavy outfit at T1 by default).
        /// </summary>
        private static bool Fits(OutfitDef o, bool male, bool raider, int band)
        {
            if (o == null || o.Weight <= 0f || !SexFits(o.Sex, male) || !Has(o.Items[ChestSlot])) return false;
            if (raider ? !o.Raiders : !o.Survivors) return false;
            return band < 0 || (o.Tier <= band && ScConfig.ClassAllowed(band, OutfitClass(o)));
        }

        private static readonly FastTags<TagGroup.Global> LightTag = FastTags<TagGroup.Global>.Parse("lightArmor"),
            MediumTag = FastTags<TagGroup.Global>.Parse("mediumArmor"), HeavyTag = FastTags<TagGroup.Global>.Parse("heavyArmor");

        /// <summary>
        /// Round GE1: a mod outfit's armor class for OutfitTierWeights - its class= when the config gives one, else its body
        /// armor item's heavyArmor / mediumArmor / lightArmor tag (2 / 1 / 0, read once); -1 when it has none (weight 1).
        /// </summary>
        internal static int OutfitClass(OutfitDef o)
        {
            if (o == null) return -1;
            if (o.Class >= 0) return o.Class;
            if (o.TagClass != -2) return o.TagClass;
            ItemClass ic = ItemClass.GetItemClass(o.Items[ChestSlot], true);
            if (ic == null) return -1;                     // not installed: read again once it is
            o.TagClass = ic.HasAnyTags(HeavyTag) ? 2 : ic.HasAnyTags(MediumTag) ? 1 : ic.HasAnyTags(LightTag) ? 0 : -1;
            return o.TagClass;
        }

        /// <summary>Round GE1: an outfit's weight for this band - its own times OutfitTierWeights[band][its class].</summary>
        internal static float OutfitWeight(OutfitDef o, int band)
        {
            return o.Weight * ScConfig.OutfitTierWeight(band, OutfitClass(o));
        }

        private static OutfitDef PickOutfit(List<OutfitDef> list, GameRandom rnd, int band)
        {
            float total = 0f;
            foreach (OutfitDef o in list) total += OutfitWeight(o, band);
            if (total <= 0f) return null;
            float r = Chance(rnd) * total;
            OutfitDef last = null;
            foreach (OutfitDef o in list)
            {
                float w = OutfitWeight(o, band);
                if (w <= 0f) continue;
                last = o;
                if (r < w) return o;
                r -= w;
            }
            return last;
        }

        /// <summary>
        /// A whole mod outfit, with the outfit share, when one fits: every piece of the main outfit with the same piece and
        /// body-armor chances as a vanilla set, a piece swapped (SurvivorGearMixChance) only for one of an outfit of the same
        /// mix group that fits too. False (nothing changed) when none fits or the share does not come up.
        /// Round GE1: picked by OutfitWeight (light outfits rarer at T3, as light vanilla sets are); each piece's quality is
        /// the band's armor range (GearQualityByTier), never above 5.
        /// Round PT1: the weights are odds too - the outfit picked is kept with ScConfig.OutfitKeepOdds (its class's weight over
        /// the heaviest of the band's row), else false: she wears the vanilla sets, so a T1 rarely wears a medium outfit and
        /// never a heavy one (OutfitClassMinTier, Fits).
        /// </summary>
        private static bool RollOutfit(Look look, GameRandom rnd, bool raider, int band, int qMin, int qMax)
        {
            float share = raider ? ScConfig.RaiderOutfitShare : ScConfig.SurvivorOutfitShare;
            List<OutfitDef> auto = share > 0f ? ScAutoOutfits.All : null;     // round AO1: 0-XNPCCore's pool's other mod sets
            if (share <= 0f || (ScConfig.Outfits.Count == 0 && auto.Count == 0)) return false;
            var fit = new List<OutfitDef>();
            foreach (OutfitDef o in ScConfig.Outfits) if (Fits(o, look.Male, raider, band)) fit.Add(o);
            foreach (OutfitDef o in auto) if (Fits(o, look.Male, raider, band)) fit.Add(o);    // round AO1: after the table's
            if (fit.Count == 0 || Chance(rnd) >= share) return false;
            OutfitDef main = PickOutfit(fit, rnd, band);
            if (main == null) return false;
            if (Chance(rnd) >= ScConfig.OutfitKeepOdds(band, OutfitClass(main))) return false;     // round PT1: weights as odds
            List<OutfitDef> mates = main.Mix.Length == 0 ? null
                : fit.FindAll(o => o != main && string.Equals(o.Mix, main.Mix, StringComparison.OrdinalIgnoreCase));
            for (int slot = 0; slot < 4; slot++)
            {
                bool must = slot == ChestSlot && ScConfig.SurvivorGearAlwaysChest;
                if (!must && Chance(rnd) >= ScConfig.SurvivorGearPieceChance) continue;
                string item = Piece(main, slot, look.Male, rnd);       // round AO1: an automatic outfit's variant
                if (mates != null && mates.Count > 0 && Chance(rnd) < ScConfig.SurvivorGearMixChance)
                {
                    OutfitDef other = PickOutfit(mates, rnd, band);
                    string swap = other != null ? Piece(other, slot, look.Male, rnd) : "";
                    if (Has(swap)) item = swap;
                }
                if (!Has(item)) continue;
                look.Gear[slot] = item;
                look.Quality[slot] = ScGearQuality.Cap(rnd != null ? rnd.RandomRange(qMin, qMax + 1) : qMin, "outfit piece");   // round GE1: never 6
            }
            return true;
        }

        /// <summary>
        /// A mod outfit by its id ("TG_HitGirl") or the id past its pack prefix ("HitGirl"); null if none. Round AO1: then an
        /// automatic outfit by its ArmorGroup ("groupX"), or by that name past "group" ("X").
        /// </summary>
        public static OutfitDef FindOutfit(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (OutfitDef o in ScConfig.Outfits) if (string.Equals(o.Id, name, StringComparison.OrdinalIgnoreCase)) return o;
            foreach (OutfitDef o in ScConfig.Outfits)
            {
                int u = o.Id.IndexOf('_');
                if (u >= 0 && string.Equals(o.Id.Substring(u + 1), name, StringComparison.OrdinalIgnoreCase)) return o;
            }
            List<OutfitDef> auto = ScAutoOutfits.All;
            foreach (OutfitDef o in auto) if (string.Equals(o.Id, name, StringComparison.OrdinalIgnoreCase)) return o;
            foreach (OutfitDef o in auto)
                if (o.Id.StartsWith("group", StringComparison.OrdinalIgnoreCase) && string.Equals(o.Id.Substring(5), name, StringComparison.OrdinalIgnoreCase)) return o;
            return null;
        }

        /// <summary>The ids of the mod outfits whose pack is installed (round AO1: and of the automatic ones, unless withAuto is false).</summary>
        public static List<string> InstalledOutfits(bool withAuto = true)
        {
            var ids = new List<string>();
            foreach (OutfitDef o in ScConfig.Outfits) if (Has(o.Items[ChestSlot])) ids.Add(o.Id);
            if (withAuto) foreach (OutfitDef o in ScAutoOutfits.All) ids.Add(o.Id);
            return ids;
        }

        /// <summary>
        /// 0 any, 1 male only, 2 female only: the sex of the first single-sex Outfits entry listing this item. Round AO1: else
        /// the automatic outfits' (0-XNPCCore's sex for the piece, ScAutoOutfits.SexOf), unless withAuto is false.
        /// </summary>
        private static int ItemSex(string item, bool withAuto = true)
        {
            foreach (OutfitDef o in ScConfig.Outfits)
            {
                if (o.Sex == 0) continue;
                for (int i = 0; i < 4; i++) if (string.Equals(o.Items[i], item, StringComparison.OrdinalIgnoreCase)) return o.Sex;
            }
            return withAuto ? ScAutoOutfits.SexOf(item) : 0;
        }

        /// <summary>
        /// Round AO1: an outfit's piece for this slot - an Outfits entry's own item (no draw, so its rolls are as before), an
        /// automatic outfit's variant for the wearer's sex (one draw only when the slot has more than one); "" when none.
        /// </summary>
        internal static string Piece(OutfitDef o, int slot, bool male, GameRandom rnd)
        {
            if (o == null) return "";
            if (!o.Auto) return o.Items[slot];
            string[][] v = male ? o.MaleVariants : o.FemaleVariants;
            if (v == null || v[slot] == null || v[slot].Length == 0) return "";
            if (v[slot].Length == 1) return v[slot][0];
            return v[slot][rnd != null ? rnd.RandomRange(0, v[slot].Length) : 0];
        }

        /// <summary>
        /// Round AO1: the chance that a new NPC of this side, band (0-2) and sex wears an outfit `which` picks - the outfit
        /// share times those outfits' part of the OutfitWeight of every outfit that fits (Outfits and automatic), as
        /// RollOutfit draws it (sc gear auto). Round PT1: times each one's keep odds (ScConfig.OutfitKeepOdds).
        /// </summary>
        internal static float OutfitOdds(Predicate<OutfitDef> which, bool raider, int band, bool male)
        {
            float share = raider ? ScConfig.RaiderOutfitShare : ScConfig.SurvivorOutfitShare;
            float total = 0f, part = 0f;
            foreach (List<OutfitDef> list in new[] { ScConfig.Outfits, ScAutoOutfits.All })
                foreach (OutfitDef o in list)
                {
                    if (!Fits(o, male, raider, band)) continue;
                    float w = OutfitWeight(o, band);
                    if (w <= 0f) continue;
                    total += w;
                    if (which(o)) part += w * ScConfig.OutfitKeepOdds(band, OutfitClass(o));     // round PT1
                }
            return total > 0f ? share * part / total : 0f;
        }

        /// <summary>
        /// Puts a whole vanilla set or mod outfit on (an outfit by its id, FindOutfit), or "none" strips everything. False
        /// when there is no such set or installed outfit, or the outfit is built for the other sex. Quality from the band's
        /// GearQualityByTier range (sc spawn), or SurvivorGearQualityMin..Max when it is unknown (-1, sc gear); never above 5
        /// (round GE1).
        /// </summary>
        public static bool WearSet(Look look, string set, GameRandom rnd, int band = -1)
        {
            if (look == null) return false;
            if (string.Equals(set, "none", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < Look.Places; i++) { look.Gear[i] = ""; look.Quality[i] = 1; }      // round CC1: the garments too
                return true;
            }
            int qMin, qMax;
            ScConfig.GearQuality(band, out qMin, out qMax);
            OutfitDef outfit = FindOutfit(set);
            if (outfit != null)
            {
                if (!SexFits(outfit.Sex, look.Male) || !Has(outfit.Items[ChestSlot])) return false;
                for (int slot = 0; slot < 4; slot++)
                {
                    string pick = Piece(outfit, slot, look.Male, rnd);     // round AO1: an automatic outfit's variant
                    string item = Has(pick) ? pick : "";
                    look.Gear[slot] = item;
                    look.Quality[slot] = ScGearQuality.Cap(item.Length > 0 && rnd != null ? rnd.RandomRange(qMin, qMax + 1) : qMin, "outfit piece");
                }
                return true;
            }
            bool any = false;
            for (int slot = 0; slot < 4; slot++)
            {
                string item = SetItem(set, slot);
                look.Gear[slot] = item;                 // a set without this piece leaves the slot bare, never the old piece
                look.Quality[slot] = ScGearQuality.Cap(item.Length > 0 && rnd != null ? rnd.RandomRange(qMin, qMax + 1) : qMin, "armor piece");
                if (item.Length > 0) any = true;
            }
            return any;
        }

        /// <summary>
        /// Corrects a stored look to today's rules, in place, once per look per session: P2's excluded hair (FixHair) and
        /// round 31's natural hair color for the skin (FixHairColor; round 32c: for the face too). e / name only name the NPC
        /// in the hair color fix's log line (name: whose look it is; null = the body's own name; without e, name is used as
        /// it is). Never changes a look's race (tone): round 32 review L2 - the missing-assets fallback used to rewrite the look
        /// here, and the look is often a member's, prospect's, enclave or band person's own record, so one session without
        /// Vanity Vault turned every such record into White/01 for good. The fallback now lives in BuildArchetype, on the copy
        /// a body is built from. Its variant only in one case (round 33a, FixVariant): a race the game lists this session that
        /// has no such face, while that face has no assets.
        /// </summary>
        public static void Validate(Look look, Entity e = null, string name = null)
        {
            if (look == null || look.Validated) return;
            try
            {
                FixHair(look);          // P2; round tw2: SurvivorExcludeHairs too, either sex
                // round 33a (round 32 review L3), before the hair color (it reads the face): its own try, so a fault there
                // never keeps the hair rules from running
                try { FixVariant(look, e, name); }
                catch (Exception ex) { ScLog.Once("looks-fix-variant", ex); }
                FixHairColor(look, e, name);    // round 31
                look.Validated = true;      // a thrown check is retried on the next use
            }
            catch (Exception ex) { ScLog.Once("looks-validate", ex); }
        }

        /// <summary>
        /// Round 33a (round 32 review L3): a stored look whose race the game lists this session (GetRaceList for its sex) but
        /// whose face (variant) that race does not have (GetVariantList) - another race mod's race with fewer faces, a race mod
        /// updated since - gets one of the race's own faces, picked by a stable hash of the look (RepairedVariant), in place,
        /// so the record saves it. Only while its own face's base assets are missing (PartsExist: a face that builds is left as
        /// it is, whatever the list says) and the new face's are there. A race the game does not list this session (Vanity
        /// Vault's tones without Vanity Vault: round 32 review L2) is NEVER touched - BuildArchetype builds that body with the
        /// default face, on the copy only. A creator face is the character's own and is left as it is (built as BuildArchetype
        /// does). One log line per repair.
        /// </summary>
        private static void FixVariant(Look look, Entity e, string name)
        {
            if (look == null || look.CreatorFace || string.IsNullOrEmpty(look.Race)) return;
            EnsureCatalogue();
            List<string> races = SDCSDataUtils.GetRaceList(look.Male);
            if (ListedRace(races, look.Race) == null) return;       // not this session's race: hands off
            List<string> variants = SDCSDataUtils.GetVariantList(look.Male, look.Race);
            int to = RepairedVariant(look, races, variants);
            if (to <= 0 || to == look.Variant) return;
            if (PartsExist(look.ToArchetype())) return;                // the face builds as it is
            Archetype a = look.ToArchetype();
            a.Variant = to;
            if (!PartsExist(a))
            {
                ScLog.Once("looks-fix-variant-noassets-" + look.Race + "/" + to, "looks: race " + look.Race + " lists face " + to + " but has no body assets for it"
                           + " - a stored " + look.Race + "/" + look.Variant + " is left as it is (built with the default face)");
                return;
            }
            int was = look.Variant;
            look.Variant = to;
            ScLog.Out("looks: " + Label(e, name) + " face " + was + " -> " + to + " (race " + look.Race + " has faces " + VariantsText(variants)
                      + " this session; face " + was + " is not one of them)");
        }

        /// <summary>Round 33a, pure: the game's spelling of race in its race list (trimmed, any case), or null when it is not listed.</summary>
        internal static string ListedRace(List<string> races, string race)
        {
            if (races == null || string.IsNullOrEmpty(race)) return null;
            string r = race.Trim();
            if (r.Length == 0) return null;
            foreach (string x in races) if (x != null && string.Equals(x.Trim(), r, StringComparison.OrdinalIgnoreCase)) return x;
            return null;
        }

        /// <summary>
        /// Round 33a, pure: the faces of a race's variant list (SDCSDataUtils.GetVariantList's strings), each once, at least 1,
        /// in ascending order (so a pick by index never depends on the game's load order).
        /// </summary>
        internal static List<int> Faces(List<string> variants)
        {
            var faces = new List<int>();
            if (variants == null) return faces;
            foreach (string v in variants)
            {
                int n;
                if (v != null && int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 1 && !faces.Contains(n)) faces.Add(n);
            }
            faces.Sort();
            return faces;
        }

        /// <summary>Round 33a, pure: this face is in the race's variant list - true when the list holds no face at all (the game could not tell).</summary>
        internal static bool HasVariant(List<string> variants, int variant)
        {
            List<int> faces = Faces(variants);
            return faces.Count == 0 || faces.Contains(variant);
        }

        /// <summary>Round 33a, pure: "1-4" for a run, "1, 3, 5" otherwise, "none" for none (log lines).</summary>
        internal static string VariantsText(List<string> variants)
        {
            List<int> faces = Faces(variants);
            if (faces.Count == 0) return "none";
            bool run = faces[faces.Count - 1] - faces[0] == faces.Count - 1;
            if (run && faces.Count > 2) return faces[0].ToString(CultureInfo.InvariantCulture) + "-" + faces[faces.Count - 1].ToString(CultureInfo.InvariantCulture);
            var parts = new List<string>(faces.Count);
            foreach (int f in faces) parts.Add(f.ToString(CultureInfo.InvariantCulture));
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>
        /// Round 33a, pure (FixVariant): the face a stored look gets when its race is in races (the game's list for its sex)
        /// and its variant is not in that race's variants - one of them by FNV-1a of the look's sex, race, old face, hair, eyes
        /// and beard (not its hair color, which the hair fix may change after this), so the same person gets the same face on
        /// every load until it is saved. 0 = leave it: no look, a creator face, a race not listed (never touched), a face the
        /// race has, or a list with no face.
        /// </summary>
        internal static int RepairedVariant(Look look, List<string> races, List<string> variants)
        {
            if (look == null || look.CreatorFace || ListedRace(races, look.Race) == null) return 0;
            List<int> faces = Faces(variants);
            if (faces.Count == 0 || faces.Contains(look.Variant)) return 0;
            string seed = "face|" + (look.Male ? "M" : "F") + "|" + (look.Race ?? "").Trim().ToLowerInvariant() + "|" + look.Variant.ToString(CultureInfo.InvariantCulture)
                          + "|" + (look.Hair ?? "") + "|" + (look.Eyes ?? "") + "|" + (look.Beard ?? "");
            return faces[(int)(ScVoice.Fnv(seed) % (uint)faces.Count)];
        }

        /// <summary>
        /// Round 32 review L2: are this look's base body/head assets missing this session (its race or face not loaded,
        /// e.g. Vanity Vault's tones without Vanity Vault)? The body builder silently produces nothing for such a look.
        /// </summary>
        public static bool AssetsMissing(Look look)
        {
            if (look == null) return false;
            try { return !PartsExist(look.ToArchetype()); }
            catch (Exception ex) { ScLog.Once("looks-assets", ex); return false; }
        }

        /// <summary>
        /// Round 32 glance L1: SDCSUtils.BasePartsExist answered once per world for each sex|race|variant (cleared in Reset,
        /// at GameStarting): a look whose assets are missing no longer repeats vanilla's "base head not found" error line on
        /// every body build and portrait retry, and a normal look's four synchronous asset loads happen once.
        /// </summary>
        private static readonly Dictionary<string, bool> partsExist = new Dictionary<string, bool>();
        private static bool warnedNoDefault;

        private static bool PartsExist(Archetype a)
        {
            string k = (a.IsMale ? "M" : "F") + "|" + (a.Race ?? "") + "|" + a.Variant.ToString(CultureInfo.InvariantCulture);
            bool ok;
            if (partsExist.TryGetValue(k, out ok)) return ok;
            ok = ScDress.BasePartsListed(a) ?? SDCSUtils.BasePartsExist(a);      // round NB1: from the game's list of files, not by loading them
            partsExist[k] = ok;
            return ok;
        }

        /// <summary>
        /// Round 32 review L2: the archetype a body is built from - look.ToArchetype(), with the default face (White/01)
        /// put on the COPY when the look's own base assets are missing this session (one warning per race/face), so the
        /// body still builds and the stored look keeps its race and face for a session where they load again.
        /// </summary>
        public static Archetype BuildArchetype(Look look)
        {
            if (look == null) return null;
            Archetype a = look.ToArchetype();
            try
            {
                if (!PartsExist(a))
                {
                    ScLog.Once("look-noassets-" + look.Race + "/" + look.Variant, "look " + look.Race + "/" + look.Variant + " has no body"
                               + " assets this session - built with the default face (White/01); the stored look keeps " + look.Race + "/" + look.Variant);
                    a.Race = "White";
                    a.Variant = 1;
                    if (!PartsExist(a) && !warnedNoDefault)
                    {
                        warnedNoDefault = true;
                        ScLog.Err("the default player body (White/01) is missing too - player-body survivors will be invisible");
                    }
                }
            }
            catch (Exception ex) { ScLog.Once("looks-build-archetype", ex); }
            return a;
        }

        // ---- round 32c: Vanity Vault's faces and tones ----

        /// <summary>The face races of Vanity Vault's variants in fours: 1-4 White, 5-8 Native, 9-12 Black, 13-16 Asian.</summary>
        private static readonly string[] FaceRaces = { "White", "Native", "Black", "Asian" };

        /// <summary>
        /// Round 32c, pure: the race of a Vanity Vault face variant - 1-4 White, 5-8 Native, 9-12 Black, 13-16 Asian
        /// (SonjaFaceDecoupler.GetTrueRaceAndVariant: the mesh, brows, lips and nose a player reads as ethnicity); null outside
        /// 1-16.
        /// </summary>
        internal static string FaceRace(int variant)
        {
            return variant >= 1 && variant <= 16 ? FaceRaces[(variant - 1) / 4] : null;
        }

        /// <summary>Round 32c, pure: a race that is a Vanity Vault tone - not empty and not one of the four races.</summary>
        internal static bool IsTone(string race)
        {
            return !string.IsNullOrEmpty(race) && race.Trim().Length > 0 && ScVoice.CanonRace(race) == null;
        }

        /// <summary>Round 32c, pure: the game's race list holds Vanity Vault's tones (any name that is not one of the four races).</summary>
        internal static bool HasTone(List<string> races)
        {
            if (races == null) return false;
            foreach (string r in races) if (IsTone(r)) return true;
            return false;
        }

        /// <summary>
        /// Round 32c, pure: the tones a new face of this variant may get - its face race's SurvivorTonesByFace set, less
        /// SurvivorExcludeSkins, in the set's order and in the game's own spelling, only tones in available (the game's race
        /// list; null: no such filter). Null when the variant has no face race (outside 1-16) or its race has no set; empty
        /// when the set leaves none.
        /// </summary>
        internal static List<string> TonesForFace(int variant, List<string> available)
        {
            string face = FaceRace(variant);
            string[] set;
            if (face == null || !ScConfig.SurvivorTonesByFace.TryGetValue(face, out set) || set == null) return null;
            var keep = new List<string>(set.Length);
            foreach (string t in set)
            {
                if (string.IsNullOrEmpty(t) || ScConfig.Listed(ScConfig.SurvivorExcludeSkins, t)) continue;
                string have = t;
                if (available != null)
                {
                    have = null;
                    foreach (string a in available) if (string.Equals(a, t, StringComparison.OrdinalIgnoreCase)) { have = a; break; }
                }
                if (have != null && !keep.Contains(have)) keep.Add(have);
            }
            return keep;
        }

        /// <summary>
        /// Round 32c, pure (sc look &lt;x&gt; tone): the tone this look's face suits - its own tone when it is in TonesForFace
        /// already (why "already suits its face"), else one of them by a stable hash of the look's sex, variant, hair, eyes and
        /// beard (not its tone or hair color), so the same person gets the same tone every time. Null with why when there is
        /// none: no look, a creator face (the character's own), a vanilla race (no Vanity Vault tone), a variant outside 1-16,
        /// or no tone left for that face.
        /// </summary>
        internal static string SuitedTone(Look look, List<string> available, out string why)
        {
            why = null;
            if (look == null) { why = "no look of SC's"; return null; }
            if (look.CreatorFace) { why = "a creator face is the character's own - left as it is"; return null; }
            if (!IsTone(look.Race)) { why = "skin " + (look.Race ?? "") + " is one of the four races, not a Vanity Vault tone"; return null; }
            string face = FaceRace(look.Variant);
            if (face == null) { why = "face variant " + look.Variant + " has no face race (1-16 only)"; return null; }
            List<string> tones = TonesForFace(look.Variant, available);
            if (tones == null || tones.Count == 0) { why = "SurvivorTonesByFace leaves no tone for " + face + " faces"; return null; }
            foreach (string t in tones)
                if (string.Equals(t, look.Race.Trim(), StringComparison.OrdinalIgnoreCase)) { why = "already suits its face"; return t; }
            string seed = "tone|" + (look.Male ? "M" : "F") + "|" + look.Variant + "|" + (look.Hair ?? "") + "|" + (look.Eyes ?? "") + "|" + (look.Beard ?? "");
            return tones[(int)(ScVoice.Fnv(seed) % (uint)tones.Count)];
        }

        // ---- round 31: natural hair colors by skin (round 32c: and by face) ----

        /// <summary>
        /// Round 32c, pure: a skin's level for this sex - 2 dark (SurvivorDarkSkinsMale / Female, asked first), 1 mid
        /// (SurvivorMidSkinsMale / Female), 0 any other (every natural color: the light tones, vanilla's White, a skin in
        /// neither list).
        /// </summary>
        internal static int SkinLevel(string race, bool male)
        {
            if (string.IsNullOrEmpty(race)) return 0;
            string r = race.Trim();
            if (ScConfig.Listed(male ? ScConfig.SurvivorDarkSkinsMale : ScConfig.SurvivorDarkSkinsFemale, r)) return 2;
            if (ScConfig.Listed(male ? ScConfig.SurvivorMidSkinsMale : ScConfig.SurvivorMidSkinsFemale, r)) return 1;
            return 0;
        }

        /// <summary>
        /// Round 32c, pure: a Vanity Vault face's level for hair (HairGroupByFace) - 2 a Black face, 1 Asian or Native, 0 White;
        /// 0 too with the setting off, for one of the four vanilla races (the skin lists hold them: no Vanity Vault, unchanged)
        /// and for a variant outside 1-16.
        /// </summary>
        internal static int FaceLevel(string race, int variant)
        {
            if (!ScConfig.HairGroupByFace || !IsTone(race)) return 0;
            string face = FaceRace(variant);
            return face == "Black" ? 2 : face == "Asian" || face == "Native" ? 1 : 0;
        }

        /// <summary>
        /// Round 31: the natural hair colors a skin's group allows - SurvivorDarkSkinHairColors for a dark one,
        /// SurvivorMidSkinHairColors for a mid one; null for every other (all natural colors). group: "dark", "mid" or null.
        /// Round 32c: the group is the darker of the tone's level for this sex (SkinLevel) and the face's (FaceLevel).
        /// </summary>
        internal static List<string> AllowedHairColors(string race, int variant, bool male, out string group)
        {
            group = null;
            if (string.IsNullOrEmpty(race)) return null;
            int level = Math.Max(SkinLevel(race, male), FaceLevel(race, variant));
            if (level >= 2) { group = "dark"; return ScConfig.SurvivorDarkSkinHairColors; }
            if (level == 1) { group = "mid"; return ScConfig.SurvivorMidSkinHairColors; }
            return null;
        }

        /// <summary>Round 32c, for the hair color fix's log line: "skin Porcelain, face 10 Black: dark" ("skin Black: dark" for a vanilla race).</summary>
        internal static string GroupNote(Look look)
        {
            if (look == null) return "";
            string group;
            AllowedHairColors(look.Race, look.Variant, look.Male, out group);
            string face = IsTone(look.Race) ? FaceRace(look.Variant) : null;
            return "skin " + (look.Race ?? "") + (face != null ? ", face " + look.Variant + " " + face : "") + ": " + (group ?? "any");
        }

        /// <summary>
        /// Round 31, pure: of these natural colors (no dyed one), the ones this skin may have (AllowedHairColors), in their own
        /// order. All of them when the skin's group allows any color, or when the group's list leaves none of them (fellBack).
        /// Round 32c: the face variant and the sex count too.
        /// </summary>
        internal static List<string> NaturalIn(string race, int variant, bool male, List<string> natural, out string group, out bool fellBack)
        {
            fellBack = false;
            List<string> allow = AllowedHairColors(race, variant, male, out group);
            if (natural == null || natural.Count == 0 || allow == null) return natural;
            var keep = new List<string>(natural.Count);
            foreach (string c in natural) if (ScConfig.Listed(allow, c)) keep.Add(c);
            if (keep.Count > 0) return keep;
            fellBack = true;
            return natural;
        }

        /// <summary>Round 31 refinement: a natural color that reads as age (SurvivorGrayHairColors: 07 Gray, 08 White).</summary>
        internal static bool IsGrayHair(string color)
        {
            return ScConfig.Listed(ScConfig.SurvivorGrayHairColors, color);
        }

        /// <summary>
        /// Round 31 refinement, pure: how often a natural roll is gray or white - the gray colors' share of ALL the natural
        /// colors (today 2 of 10 = 0.2), so a group that drops the young-looking blonds and reds keeps gray and white as common
        /// as before rather than 2 in 5. 0 with no natural color.
        /// </summary>
        internal static float GrayShare(List<string> natural)
        {
            if (natural == null || natural.Count == 0) return 0f;
            int gray = 0;
            foreach (string c in natural) if (IsGrayHair(c)) gray++;
            return (float)gray / natural.Count;
        }

        /// <summary>
        /// Round 31 refinement, pure: the gray colors of this pool (gray) or the others; when that half is empty, the other half;
        /// when both are, the pool as it is.
        /// </summary>
        internal static List<string> AgePool(List<string> pool, bool gray)
        {
            if (pool == null || pool.Count == 0) return pool;
            List<string> old = pool.FindAll(IsGrayHair), young = pool.FindAll(c => !IsGrayHair(c));
            List<string> pick = gray ? old : young;
            if (pick.Count == 0) pick = gray ? young : old;
            return pick.Count > 0 ? pick : pool;
        }

        /// <summary>
        /// Round 31 refinement, pure: the colors a natural roll picks from, given its random number r (0..1): the skin's allowed
        /// natural colors (NaturalIn), their gray half when r is below GrayShare of all the natural colors, else the rest
        /// (AgePool). Every skin, light ones too: for them it changes nothing (each natural color stays 1 in 10). Round 32c:
        /// the face variant and the sex count too (NaturalIn).
        /// </summary>
        internal static List<string> NaturalPool(string race, int variant, bool male, List<string> natural, float r, out string group, out bool fellBack)
        {
            List<string> pool = NaturalIn(race, variant, male, natural, out group, out fellBack);
            if (pool == null || pool.Count == 0) return pool;
            return AgePool(pool, r < GrayShare(natural));
        }

        /// <summary>NaturalPool for a roll (one random draw when there is a natural color), with the log line (once per group) when a group's list leaves no color.</summary>
        private static List<string> NaturalPick(string race, int variant, bool male, List<string> natural, GameRandom rnd)
        {
            if (natural == null || natural.Count == 0) return natural;
            string group;
            bool fellBack;
            List<string> pool = NaturalPool(race, variant, male, natural, Chance(rnd), out group, out fellBack);
            if (fellBack) WarnEmptyGroup(group);
            return pool;
        }

        private static void WarnEmptyGroup(string group)
        {
            string key = group == "dark" ? "SurvivorDarkSkinHairColors" : "SurvivorMidSkinHairColors";
            ScLog.Once("looks-haircolor-empty-" + group, "looks: " + key + " leaves none of the game's natural hair colors - skins of that group get any natural color");
        }

        /// <summary>Roll's fallback when the game's color list cannot be read: FallbackHairColors' natural ones, for this skin (and face).</summary>
        private static string[] NaturalFallback(string race, int variant, bool male, GameRandom rnd)
        {
            List<string> l = NaturalPick(race, variant, male, Allowed(new List<string>(FallbackHairColors), ScConfig.SurvivorDyedHairColors), rnd);
            return l != null && l.Count > 0 ? l.ToArray() : FallbackHairColors;
        }

        /// <summary>
        /// Round 31: the game's natural hair colors - its list (SDCSDataUtils, the game's order: 01 Blond ... 24 Green 1 in 3.2
        /// and 3.4; Vanity Vault adds none) without SurvivorDyedHairColors; FallbackHairColors' when the list cannot be read
        /// (the same ten natural ones, 01 Blond ... 10 Red 1, in the same order).
        /// </summary>
        private static List<string> NaturalColors()
        {
            var all = new List<string>();
            try
            {
                EnsureCatalogue();
                foreach (var hc in SDCSDataUtils.GetHairColorNames()) if (!string.IsNullOrEmpty(hc.PrefabName)) all.Add(hc.PrefabName);
            }
            catch (Exception e) { ScLog.Once("looks-haircolor-list", e); }
            if (all.Count == 0) all.AddRange(FallbackHairColors);
            return Allowed(all, ScConfig.SurvivorDyedHairColors);
        }

        private static bool HasColor(List<string> list, string color)
        {
            if (list == null || string.IsNullOrEmpty(color)) return false;
            foreach (string c in list) if (string.Equals(c, color, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// Round 31, pure: the natural hair color a stored look gets instead of its own, or null when it keeps it - a creator
        /// face (X17: the character's own), no color, a dyed one (any skin may have it), a color that is not one of these natural
        /// ones (not the game's: left alone), a skin whose group allows any color or whose list leaves none (NaturalIn), or a
        /// color the group allows. The new one is picked from the group's colors by a stable hash of the look itself (FNV-1a of
        /// its sex, skin, variant, hair, color, eyes and beard), so the same person gets the same color on every load until the
        /// corrected look is saved. Refinement: from the colors of the same age - a young-looking color (not
        /// SurvivorGrayHairColors) only ever becomes another young-looking one, never gray or white (none allowed: kept); a gray
        /// one (fixed only when a custom list drops it) a gray one the group allows, else any it allows. Round 32c: the group is
        /// the darker of the tone's level for the look's sex and its face's (AllowedHairColors); the hash is unchanged.
        /// </summary>
        internal static string FixedHairColor(Look look, List<string> natural)
        {
            if (look == null || look.CreatorFace || string.IsNullOrEmpty(look.HairColor) || natural == null) return null;
            if (ScConfig.Listed(ScConfig.SurvivorDyedHairColors, look.HairColor) || !HasColor(natural, look.HairColor)) return null;
            string group;
            bool fellBack;
            List<string> pool = NaturalIn(look.Race, look.Variant, look.Male, natural, out group, out fellBack);
            if (group == null || fellBack || pool == null || pool.Count == 0 || HasColor(pool, look.HairColor)) return null;
            bool wasGray = IsGrayHair(look.HairColor);
            List<string> same = pool.FindAll(c => IsGrayHair(c) == wasGray);
            if (same.Count == 0)
            {
                if (!wasGray) return null;      // a young-looking color is never turned gray or white
                same = pool;
            }
            string seed = (look.Male ? "M" : "F") + "|" + (look.Race ?? "") + "|" + look.Variant + "|" + (look.Hair ?? "") + "|" + look.HairColor
                          + "|" + (look.Eyes ?? "") + "|" + (look.Beard ?? "");
            return same[(int)(ScVoice.Fnv(seed) % (uint)same.Count)];
        }

        /// <summary>
        /// Round 31 (mirrors P2's FixHair, from Validate): a stored look whose natural hair color its skin no longer allows
        /// (a mid or a dark skin: AllowedHairColors) is given an allowed one (FixedHairColor), in place - the body is built from
        /// it (ForEntity, X1) and a member's or prospect's record saves it. One log line per swap. Round 32c: a Vanity Vault
        /// face narrows the group too (AllowedHairColors); an enclave's or a band's person's record is validated in
        /// ScSpawn.Create before its copy is taken, so it is fixed once and saved like a member's (round 31 review L2).
        /// </summary>
        private static void FixHairColor(Look look, Entity e, string name)
        {
            string group;
            if (look == null || look.CreatorFace || string.IsNullOrEmpty(look.HairColor)) return;
            ScConfig.EnsureParsed();    // as Roll does: the groups are the config's before a stored look is changed for good
            if (AllowedHairColors(look.Race, look.Variant, look.Male, out group) == null) return;
            List<string> natural = NaturalColors();
            bool fellBack;
            NaturalIn(look.Race, look.Variant, look.Male, natural, out group, out fellBack);
            if (fellBack) { WarnEmptyGroup(group); return; }
            string to = FixedHairColor(look, natural);
            if (to == null) return;
            string was = look.HairColor;
            look.HairColor = to;
            // round 32c: "(skin Porcelain, face 10 Black: dark)" - the face and the group that decided it ("(skin Black: dark)" for a vanilla race)
            ScLog.Out("looks: " + Label(e, name) + " hair color " + was + " -> " + to + " (" + GroupNote(look) + ")");
        }

        /// <summary>"Name (id)" for a log line: name, else the body's own name; without a body, name as it is.</summary>
        private static string Label(Entity e, string name)
        {
            string n = name;
            if (string.IsNullOrEmpty(n) && e is EntityAlive)
            {
                try { n = ScCommunity.DisplayName((EntityAlive)e); }
                catch (Exception) { n = null; }
            }
            if (string.IsNullOrEmpty(n)) n = "a stored look";
            return e != null ? n + " (" + e.entityId + ")" : n;
        }

        // ---- gear on the entity ----

        /// <summary>Resolves an armor item to its equipment slot (Head 0 .. Feet 3), or -1.</summary>
        private static int SlotOf(string item, int fallback)
        {
            ItemClass ic = ItemClass.GetItemClass(item, true);
            var armor = ic as ItemClassArmor;
            if (armor != null && (int)armor.EquipSlot >= 0 && (int)armor.EquipSlot < 4) return (int)armor.EquipSlot;
            return ic != null ? fallback : -1;
        }

        /// <summary>
        /// The wanted item name per slot, resolved through each item's own EquipSlot. Round AO1 review: a client checks a
        /// piece's sex by the Outfits table only (the server's blocks.xml, the same everywhere) and trusts the server's look
        /// for the automatic outfits: their sexes come from its own 0-XNPCCore Settings.xml, which may differ from the
        /// server's, and would leave off a piece the server put on.
        /// </summary>
        private static void Wanted(Look look, string[] names, int[] quality)
        {
            for (int i = 0; i < 4; i++) { names[i] = ""; quality[i] = 1; }
            if (look == null) return;
            bool autoSex = !ScNet.IsClient;
            for (int i = 0; i < 4; i++)
            {
                if (string.IsNullOrEmpty(look.Gear[i])) continue;
                if (!SexFits(ItemSex(look.Gear[i], autoSex), look.Male))
                {
                    // a mesh built for the other sex (an old record, a hand edit): left off rather than shown broken
                    ScLog.Once("looks-sex-" + look.Gear[i] + (look.Male ? "-m" : "-f"), "armor " + look.Gear[i] + " is built for "
                               + (look.Male ? "women" : "men") + " only (Outfits, or an automatic outfit) - not put on a " + (look.Male ? "man" : "woman"));
                    continue;
                }
                int slot = SlotOf(look.Gear[i], i);
                if (slot < 0) continue;
                names[slot] = look.Gear[i];
                quality[slot] = look.Quality[i];
            }
        }

        /// <summary>A new piece of this name at this quality (what she wears for a look's piece she was never handed); null when the item is gone.</summary>
        internal static ItemValue MakeItem(string name, int quality)
        {
            ItemClass ic = ItemClass.GetItemClass(name, true);
            if (ic == null) return null;
            int q = Math.Max(1, Math.Min(6, quality));
            return new ItemValue(ic.Id, q, q, false);
        }

        /// <summary>
        /// Round n12: is this armor right for a man (male) or a woman by SC's own outfit table (ScConfig.Outfits' sex)? Round AO1:
        /// and by the automatic outfits' (ItemSex).
        /// </summary>
        internal static bool ArmorSexFits(string item, bool male)
        {
            return SexFits(ItemSex(item), male);
        }

        /// <summary>
        /// Round n12: the piece she was handed for this equipment slot (ScHanded) when it is the one wanted there - that item,
        /// with its wear and armor mods, is what she wears, not a new copy of its name. Null otherwise.
        /// </summary>
        private static ItemValue HandedPiece(EntityAlive npc, int slot, string name, int quality)
        {
#if SC_V34
            Member m = ScHanded.MemberOf(npc);
            return m != null ? ScHanded.Piece(m, slot, name, quality) : null;
#else
            return null;
#endif
        }

        /// <summary>The piece to put on for this slot: the handed one (a copy of it), else a new one of the name and quality.</summary>
        internal static ItemValue WornItem(EntityAlive npc, int slot, string name, int quality)
        {
            ItemValue handed = HandedPiece(npc, slot, name, quality);
            return handed != null ? handed.Clone() : MakeItem(name, quality);
        }

        /// <summary>
        /// Round WW1 (the user's answer, 2026-12-31: armor doesn't wear out either): nobody can repair a worn piece for them, and below half its
        /// durability it protects less. So her own pieces stay as new, and one a player handed over stays as worn as it was given
        /// (WornItem puts a copy of it on, and the member window shows its wear). Once a second, with ScLoadout.KeepWeaponsNew (Patches_Xnpc X3,
        /// X4), for SC's own bodies. Returns how many pieces had worn. A change of wear never re-dresses a body.
        /// </summary>
        internal static int KeepArmorWear(EntityAlive e)
        {
            int n = 0;
            try
            {
                if (e == null || e.equipment == null) return 0;
                Member m = null;
                bool asked = false;
                // her own grid, not GetSlotItem: another mod answers that for slots of its own (the Lockpick System's 14 to 16 in the
                // Classic Clothing System's 30), perhaps with the player's item
                ItemStackGrid grid = e.equipment.ItemGrid;
                for (int i = 0; grid != null && i < grid.Length; i++)
                {
                    ItemValue iv = grid.items[i] != null ? grid.items[i].itemValue : null;
                    if (iv == null || iv.IsEmpty() || iv.UseTimes <= 0f) continue;
                    if (!asked) { m = ScHanded.MemberOf(e); asked = true; }
                    float given = ScHanded.GivenWear(m, iv);
                    if (iv.UseTimes <= given) continue;
                    iv.UseTimes = given;
                    n++;
                }
            }
            catch (Exception ex) { ScLog.Once("armor-wear", ex); }
            return n;
        }

        /// <summary>
        /// Round n12: is what she wears in a slot already the wanted piece - the same item name, and either the handed piece's
        /// build (ScHanded.SameBuild: quality, seed, mods; its wear may differ) or, for a piece she was not handed, its quality
        /// (a Wardrobe pick that changed only the quality used to be left at the old one). Wear is never compared.
        /// </summary>
        private static bool SameWorn(EntityAlive npc, int slot, string name, int quality) { return SameWorn(npc, slot, slot, name, quality); }

        /// <summary>Round CC1: slot the equipment's, place the look's (Look.Gear), which differ for garments.</summary>
        internal static bool SameWorn(EntityAlive npc, int slot, int place, string name, int quality)
        {
            ItemValue have = npc.equipment.GetSlotItem(slot);
            string haveName = have == null || have.IsEmpty() || have.ItemClass == null ? "" : have.ItemClass.GetItemName() ?? "";
            if (!string.Equals(haveName, name, StringComparison.OrdinalIgnoreCase)) return false;
            if (name.Length == 0) return true;
            ItemValue handed = HandedPiece(npc, place, name, quality);
#if SC_V34
            if (handed != null) return ScHanded.SameBuild(have, handed);
#endif
            return !have.ItemClass.HasQuality || have.Quality == Math.Max(1, Math.Min(6, quality));
        }

        private static readonly string[] wantNames = new string[4];
        private static readonly int[] wantQuality = new int[4];

        /// <summary>
        /// Before the FIRST body build (Patches_Xnpc X1, in front of XNPC's createModel): raw slot writes, no events, so
        /// the body is generated already wearing the clothes and nothing has to be rebuilt.
        /// </summary>
        public static void StageGear(EntityAlive npc, Look look)
        {
            if (npc == null || npc.equipment == null || look == null || !look.HasGear) return;
            try
            {
                if (ScClassic.Wears(look)) { ScClassic.Stage(npc, look); return; }       // round CC1
                Wanted(look, wantNames, wantQuality);
                for (int slot = 0; slot < 4; slot++)
                {
                    if (wantNames[slot].Length == 0) continue;
                    ItemValue iv = WornItem(npc, slot, wantNames[slot], wantQuality[slot]);    // n12: a handed piece as it was handed
#if SC_V34
                    // 3.4: no SetSlotItemRaw - the equipment grid's slot written directly is the same raw write (Equipment
                    // does not listen to its grid; only SetSlotItem raises OnChanged)
                    if (iv != null) npc.equipment.ItemGrid[slot] = new ItemStack(iv, 1);
#else
                    if (iv != null) npc.equipment.SetSlotItemRaw(slot, iv);
#endif
                }
                npc.equipment.ResetArmorGroups();
            }
            catch (Exception e) { ScLog.Once("looks-stage", e); }
        }

        /// <summary>
        /// Makes the loaded entity wear exactly what the look says (equipment is never saved for NPCs, so this
        /// runs from the relink tick). Returns true when something changed and the body was rebuilt.
        /// On one of the community's 0-XNPCCore survivors every SetSlotItem would also fire XNPC's equipment handler,
        /// which rebuilds the whole body - up to four rebuilds before ours - so its own switch for that
        /// (EModelSdcsNpc.SuppressEquipmentRebuild) is held on for the loop and the body is rebuilt once after it.
        /// </summary>
        public static bool SyncGear(EntityAlive npc, Look look)
        {
            if (npc == null || npc.equipment == null || look == null || !IsSurvivor(npc)) return false;
            if (ScClassic.Wears(look)) return ScClassic.Sync(npc, look);      // round CC1: ten slots, built once the garments are fitted
            EModelSdcsNpc x = ScXnpc.IsBody(npc) ? npc.emodel as EModelSdcsNpc : null;
            bool wasSuppressed = x != null && x.SuppressEquipmentRebuild;
            try
            {
                Wanted(look, wantNames, wantQuality);
                bool stripped = ScClassic.Strip(npc), changed = stripped;          // round CC1: no garments under the game's armor
                if (x != null) x.SuppressEquipmentRebuild = true;
                try
                {
                    for (int slot = 0; slot < 4; slot++)
                    {
                        // round n12: the name, and the handed piece's build or the quality (SameWorn) - not the name alone
                        if (SameWorn(npc, slot, wantNames[slot], wantQuality[slot])) continue;
                        npc.equipment.SetSlotItem(slot, wantNames[slot].Length > 0 ? WornItem(npc, slot, wantNames[slot], wantQuality[slot]) : null);
                        changed = true;
                    }
                }
                finally
                {
                    if (x != null) x.SuppressEquipmentRebuild = wasSuppressed;
                }
                if (stripped) ScClassic.SetResist(npc, look);
                if (changed) Rebuild(npc);
                return changed;
            }
            catch (Exception e)
            {
                ScLog.Once("looks-sync", e);
                return false;
            }
        }

        /// <summary>
        /// Regenerates the body meshes from the archetype and the equipment slots. One of our XNPC bodies is rebuilt
        /// through XNPC's own GenerateMeshes (the "new" one on EModelSdcsNpc, which also guards against its equipment
        /// handler re-entering), not through its UpdateEquipment: that one does nothing while the animator is disabled,
        /// as on a hidden or culled body. Patches_Xnpc (X2) re-roots the new eyes after it.
        /// </summary>
        public static void Rebuild(EntityAlive npc)
        {
            try
            {
                EModelSdcsNpc x = ScXnpc.IsBody(npc) ? npc.emodel as EModelSdcsNpc : null;
                if (x == null) return;
                x.GenerateMeshes();
                npc.ReassignEquipmentTransforms();
                x.EnsureTestAnimatorController("SurvivorCommunity");   // what XNPC's own rebuild does after the meshes
            }
            catch (Exception e) { ScLog.Once("looks-rebuild", e); }
            // round MP1: every look the server changes on a live body ends in this rebuild (Apply, SyncGear, Sync, sc paint):
            // the clients that have the body get the new look (when it differs from the one they were sent)
            if (npc != null && !npc.isEntityRemote) LookChanged(npc);
        }

        /// <summary>A whole new face (same sex) plus the look's gear, applied to a loaded survivor.</summary>
        public static void Apply(EntityAlive npc, Look look)
        {
            EModelSDCS m = ScXnpc.IsBody(npc) ? (EModelSDCS)npc.emodel : null;
            if (m == null || look == null) return;
            try
            {
                look.Male = m.isMale;               // the rig and animator are per sex: never flip it on a live entity
                Validate(look, npc);
                m.archetype = BuildArchetype(look);
                session[npc.entityId] = look;
                if (!SyncGear(npc, look)) Rebuild(npc);
            }
            catch (Exception e) { ScLog.Once("looks-apply", e); }
        }

        /// <summary>Relink: a member wearing the player's body keeps the registry's look and gear.</summary>
        public static void Sync(Member m, EntityAlive npc)
        {
            if (m == null || npc == null || !IsSurvivor(npc)) return;
            if (m.Look == null)
            {
                m.Look = Get(npc);      // joined before the record carried a look: adopt what they rolled
                return;
            }
            ScClassic.Record(m.Look, ScCommunity.ClassName(npc), m);      // round CC1
            Look live;
            if (!session.TryGetValue(npc.entityId, out live) || !ReferenceEquals(live, m.Look))
            {
                // the entity was built from another look (record unreadable at init): take the record's face too
                session[npc.entityId] = m.Look;
                sessionClass[npc.entityId] = ScCommunity.ClassName(npc);
                EModelSDCS em = npc.emodel as EModelSDCS;
                if (em != null)
                {
                    m.Look.Male = em.isMale;
                    Validate(m.Look, npc, m.Name);
                    em.archetype = BuildArchetype(m.Look);
                    if (!SyncGear(npc, m.Look)) Rebuild(npc);
                }
                return;
            }
            SyncGear(npc, m.Look);
        }

        /// <summary>
        /// sc gear sim: n clothes rolls at this effective band (-1 = unknown) without making anyone - how many wear a mod
        /// outfit (and which), the vanilla sets' weight classes, and the quality. Sex alternates unless one is given.
        /// </summary>
        public static string SimulateGear(int n, bool raider, int band, int sex)
        {
            World w = ScCommunity.World;
            GameRandom rnd = w != null ? w.GetGameRandom() : null;
            var look = new Look();
            int outfits = 0, autoOutfits = 0, bare = 0, pieces = 0, qSum = 0, qLo = 99, qHi = 0;     // round AO1: autoOutfits
            var byOutfit = new Dictionary<string, int>();
            var classes = new int[4];      // light, medium, heavy, unlisted
            var outfitClasses = new int[4];   // round GE1: the mod outfits' light, medium, heavy, untagged
            for (int i = 0; i < n; i++)
            {
                look.Male = sex == 1 || (sex == 0 && i % 2 == 0);
                RollGear(look, rnd, raider, band);
                for (int s = 0; s < 4; s++)
                {
                    if (look.Gear[s].Length == 0) continue;
                    pieces++;
                    qSum += look.Quality[s];
                    qLo = Math.Min(qLo, look.Quality[s]);
                    qHi = Math.Max(qHi, look.Quality[s]);
                }
                string chest = look.Gear[ChestSlot];
                if (chest.Length == 0) { bare++; continue; }
                OutfitDef o = null;
                foreach (OutfitDef d in ScConfig.Outfits) if (string.Equals(d.Items[ChestSlot], chest, StringComparison.OrdinalIgnoreCase)) { o = d; break; }
                if (o == null) foreach (OutfitDef d in ScAutoOutfits.All) if (ScAutoOutfits.Has(d, ChestSlot, chest)) { o = d; break; }   // round AO1
                if (o != null)
                {
                    outfits++;
                    if (o.Auto) autoOutfits++;
                    int oc = OutfitClass(o);
                    outfitClasses[oc >= 0 && oc <= 2 ? oc : 3]++;
                    int c;
                    byOutfit.TryGetValue(o.Id, out c);
                    byOutfit[o.Id] = c + 1;
                    continue;
                }
                string set = chest.StartsWith("armor", StringComparison.Ordinal) && chest.EndsWith("Outfit", StringComparison.Ordinal)
                    ? chest.Substring(5, chest.Length - 11) : null;
                int k;
                classes[set != null && ScConfig.GearSetTiers.TryGetValue(set, out k) ? k : 3]++;
            }
            var sb = new StringBuilder();
            sb.Append("[SC] ").Append(n).Append(raider ? " raider" : " survivor").Append(" outfits (")
              .Append(sex == 1 ? "men, " : sex == 2 ? "women, " : "").Append(band >= 0 ? "band " + band : "band unknown").Append("): ")
              .Append(outfits).Append(" mod outfits (").Append((100.0 * outfits / Math.Max(1, n)).ToString("0.0")).Append("%")
              .Append(", automatic ").Append(autoOutfits).Append(" = ").Append((100.0 * autoOutfits / Math.Max(1, n)).ToString("0.0")).Append("%)");   // round AO1
            if (byOutfit.Count > 0)
            {
                var top = new List<KeyValuePair<string, int>>(byOutfit);
                top.Sort((a, b) => b.Value.CompareTo(a.Value));
                sb.Append(" [");
                for (int i = 0; i < top.Count; i++) sb.Append(i > 0 ? " " : "").Append(top[i].Key).Append('=').Append(top[i].Value);
                sb.Append(']');
            }
            if (outfits > 0)
                sb.Append(", outfits light/medium/heavy/untagged ").Append(outfitClasses[0]).Append('/').Append(outfitClasses[1]).Append('/')
                  .Append(outfitClasses[2]).Append('/').Append(outfitClasses[3]);
            sb.Append(", vanilla light/medium/heavy/other ").Append(classes[0]).Append('/').Append(classes[1]).Append('/').Append(classes[2]).Append('/').Append(classes[3]);
            if (bare > 0) sb.Append(", ").Append(bare).Append(" without body armor");
            if (pieces > 0) sb.Append(", quality ").Append(qLo).Append('-').Append(qHi).Append(" avg ").Append(((double)qSum / pieces).ToString("0.00", CultureInfo.InvariantCulture));
            sb.Append(" (installed outfits ").Append(InstalledOutfits(false).Count).Append('/').Append(ScConfig.Outfits.Count)
              .Append(", automatic ").Append(ScAutoOutfits.All.Count).Append(')');   // round AO1
            sb.Append(", Q6 capped this session ").Append(ScGearQuality.Capped);   // round GE1
            return sb.ToString();
        }

        /// <summary>
        /// Round HS1, sc look sim [n] [male|female]: n new faces of each sex asked (both without one) rolled as a new
        /// survivor's are, without making anyone, one line per sex: how many are bald (against SurvivorBaldChance /
        /// SurvivorBaldChanceFemale), for men how many of those with hair wear a long style (SurvivorLongHairsMale) and how
        /// many a no-roll style (SurvivorNoRollHairsMale: 0 expected), and the styles, most common first. The review's L2: on
        /// a GameRandom of its own (freed after), so the world's shared one is not advanced; the long styles' log line is left
        /// to a real roll.
        /// </summary>
        public static List<string> SimulateHair(int n, bool men, bool women)
        {
            var lines = new List<string>();
            GameRandom rnd = GameRandomManager.Instance.CreateGameRandom(Environment.TickCount);
            simulating = true;
            try
            {
                if (men) lines.Add(SimulateSex(n, true, rnd));
                if (women) lines.Add(SimulateSex(n, false, rnd));
            }
            finally
            {
                simulating = false;
                GameRandomManager.Instance.FreeGameRandom(rnd);
            }
            return lines;
        }

        private static string SimulateSex(int n, bool male, GameRandom rnd)
        {
            int bald = 0, longs = 0, noRoll = 0;
            var by = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                Look l = Roll(male, rnd, false);
                string h = l.Hair ?? "";
                if (h.Length == 0) { bald++; continue; }
                if (male && ScConfig.Listed(ScConfig.SurvivorLongHairsMale, h)) longs++;
                if (male && ScConfig.Listed(ScConfig.SurvivorNoRollHairsMale, h)) noRoll++;
                int c;
                by.TryGetValue(h, out c);
                by[h] = c + 1;
            }
            int haired = n - bald;
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("[SC] ").Append(n).Append(male ? " men" : " women").Append(": ").Append(bald).Append(" bald (")
              .Append((100.0 * bald / Math.Max(1, n)).ToString("0.0", inv)).Append("%; ")
              .Append(male ? "SurvivorBaldChance " + ScConfig.SurvivorBaldChance.ToString("0.###", inv)
                           : "SurvivorBaldChanceFemale " + ScConfig.SurvivorBaldChanceFemale.ToString("0.###", inv)).Append(')');
            if (male)
            {
                var named = new List<string>();
                try
                {
                    foreach (string h in SDCSDataUtils.GetHairNames(true, SDCSDataUtils.HairTypes.Hair))
                        if (ScConfig.Listed(ScConfig.SurvivorNoRollHairsMale, h)) named.Add(h);
                }
                catch (Exception e) { ScLog.Once("looks-sim-names", e); }
                sb.Append(", ").Append(longs).Append(" of ").Append(haired).Append(" with hair in a long style (")
                  .Append((100.0 * longs / Math.Max(1, haired)).ToString("0.0", inv)).Append("%; MaleLongHairChance ")
                  .Append(ScConfig.MaleLongHairChance.ToString("0.###", inv)).Append("), ")
                  .Append(noRoll).Append(" in a no-roll style (").Append(named.Count).Append(" in the game: ")
                  .Append(named.Count > 0 ? string.Join(", ", named.ToArray()) : "none").Append(')');
            }
            sb.Append(" [");
            var top = new List<KeyValuePair<string, int>>(by);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            for (int i = 0; i < top.Count; i++)
                sb.Append(i > 0 ? " " : "").Append(top[i].Key)
                  .Append(male && ScConfig.Listed(ScConfig.SurvivorLongHairsMale, top[i].Key) ? "*" : "")
                  .Append('=').Append(top[i].Value);
            sb.Append(']').Append(male ? " (* = long)" : "");
            return sb.ToString();
        }

        public static string Describe(Look l)
        {
            if (l == null) return "-";
            var sb = new StringBuilder();
            sb.Append(l.Male ? "male " : "female ").Append(l.Race ?? "").Append('/').Append(l.Variant);
            sb.Append(" hair ").Append(string.IsNullOrEmpty(l.Hair) ? "none" : l.Hair);
            if (!string.IsNullOrEmpty(l.HairColor)) sb.Append(" (").Append(l.HairColor).Append(')');
            string facial = (l.Mustache ?? "") + "/" + (l.Chops ?? "") + "/" + (l.Beard ?? "");
            if (l.Male && facial != "//") sb.Append(" facial ").Append(facial);
            sb.Append(" eyes ").Append(l.Eyes ?? "");
            sb.Append(" gear [").Append(l.EncodeGear()).Append(']');
            if (l.HasPaint) sb.Append(' ').Append(DescribePaints(l));
            if (l.CreatorFace) sb.Append(" (creator face)");   // round 31
            return sb.ToString();
        }

        public static string DescribePaints(Look l)
        {
            if (l == null || !l.HasPaint) return "no paints";
            return "paint " + (string.IsNullOrEmpty(l.BodyPaint) ? "-" : l.BodyPaint) + "/" + (string.IsNullOrEmpty(l.FacePaint) ? "-" : l.FacePaint)
                   + " tattoo " + (string.IsNullOrEmpty(l.Tattoo) ? "-" : l.Tattoo);
        }

        // ---- round MP1: one look on every machine (NetPackageScLook, NetPackageScLookRequest) ----
        //
        // Every machine builds SC's bodies (X1), but only the server knows their looks (the registry, the session, Pending at
        // the spawn). Before MP1 each client rolled its own, so every player saw a different person. Now the server is the
        // authority and a client builds its copy from the look the server sent for it:
        //  - the server sends a body's look to a client right BEFORE the game starts sending the body to it (OnTrackStart,
        //    from Patches_LookNet.Patch_TrackStart): the client keeps it, and its copy is built from it the first time. After
        //    the spawn package the game sends packages whose handling builds the copy at once (World.GetEntity forces a
        //    pending body), so a look sent after the spawn would always come too late;
        //  - a copy built without it (the join, before the two hellos are through; a look the server had not got yet) wears a
        //    placeholder - this machine's earlier look for the id, else a roll, as before MP1 - asks the server
        //    (NetPackageScLookRequest: once per copy, again while unanswered, AskTries in all) and is rebuilt when the answer
        //    comes, one body per frame (a crowd never in one frame);
        //  - a look the server changes on a live body (Wardrobe, member panel, sc look / paint / gear, a creator face, the
        //    relink) ends in Rebuild, and LookChanged sends it to every client that has the body.
        // A client keeps the looks it was sent for the session (cleared at the world's start and end): a body that leaves its
        // range and comes back is built from the kept look and asks again, unless the server's look came first.
        // Single player and the host's own bodies: none of this runs (no remote copy, no client to send to).

        /// <summary>Round MP1, client: a look the server sent for a body.</summary>
        private sealed class Received
        {
            /// <summary>The server's look; null when the server has none of SC's for the body (it answered "none").</summary>
            public Look Look;
            /// <summary>The entity class it was sent for: a copy of another class (a recycled id) does not take it.</summary>
            public int Class;
            /// <summary>Where the server's look came from (member, prospect, session, roll, creator face ...).</summary>
            public string Source = "";
            /// <summary>It came for the copy loaded now, or about to be built: that copy asks for nothing.</summary>
            public bool Fresh;
        }

        /// <summary>Round MP1, client: a copy's open question - when to ask (again), and how often it was asked.</summary>
        private sealed class Asked
        {
            public float Due;
            public int Tries;
        }

        /// <summary>Round MP1, client: the looks the server sent, by entity id. Session only.</summary>
        private static readonly Dictionary<int, Received> received = new Dictionary<int, Received>();
        /// <summary>Round MP1, client: the copies waiting for the server's look, by entity id.</summary>
        private static readonly Dictionary<int, Asked> asks = new Dictionary<int, Asked>();
        private static readonly List<int> netScratch = new List<int>();
        /// <summary>Round MP1, client: copies built before their look came, rebuilt one per frame (NetTick).</summary>
        private static readonly Queue<int> rebuilds = new Queue<int>();
        private static readonly HashSet<int> rebuildQueued = new HashSet<int>();
        /// <summary>Round MP1, server: each body's look as last sent to a client (Wire), so a rebuild that changed nothing sends nothing.</summary>
        private static readonly Dictionary<int, string> sentLook = new Dictionary<int, string>();
        /// <summary>Round MP1, client: the world whose EntityUnloadedDelegates tells this machine a copy left.</summary>
        private static World unloadHooked;
        /// <summary>Round MP1: a copy asks this often in all (the first ask and the retries) before it keeps its placeholder.</summary>
        private const int AskTries = 3;
        private const float AskRetrySeconds = 4f;
        /// <summary>Round MP1: asks sent per frame at most (the join: every body around the player at once).</summary>
        private const int AsksPerFrame = 8;
        /// <summary>Round MP1: kept looks above this drop the ones of bodies not loaded now.</summary>
        private const int ReceivedCap = 2048;

        /// <summary>Round MP1: the look as it goes over the wire - the face (paints and the creator flag in it) and the gear with qualities.</summary>
        internal static string Wire(Look l)
        {
            return l == null ? "" : l.Encode() + "\n" + l.EncodeGear();
        }

        /// <summary>Round MP1: forgets the looks sent and received, and the open questions (the world's start and end).</summary>
        public static void ResetNet()
        {
            received.Clear();
            asks.Clear();
            rebuilds.Clear();
            rebuildQueued.Clear();
            sentLook.Clear();
            UnhookUnloads();
        }

        // -- server --

        /// <summary>
        /// Round MP1, server (Patches_LookNet.Patch_TrackStart): the game is about to start sending this body to a remote
        /// player. One of SC's bodies sends its look first, to a client that said hello with SC's protocol. A body with no
        /// look of SC's yet sends nothing: the client's copy asks for it once built.
        /// </summary>
        internal static void OnTrackStart(Entity e, EntityPlayer player)
        {
            EntityAlive npc = e as EntityAlive;
            if (npc == null || npc.isEntityRemote || !ScXnpc.IsBody(npc) || !ScNet.ClientMatches(player)) return;
            Look l = Get(npc);
            if (l == null) return;
            if (SendLook(player, npc, l)) Patches_Xnpc.Count("mp1-look-pushed");
        }

        /// <summary>
        /// Round MP1, server (NetPackageScLookRequest): a client asks for a body's look. Answered to that client alone, with
        /// the look the server has (Get: never rolled for the asking) or "none of SC's"; only for a body the game sends that
        /// player (its copy exists there: a request cannot fish for others), and only to a client that said hello with SC's
        /// protocol. A body the server does not have loaded is not answered: the client asks again, then gives up.
        /// </summary>
        internal static void OnLookRequest(ClientInfo sender, int entityId)
        {
            try
            {
                World w = ScCommunity.World;
                if (sender == null || w == null || !ScCommunity.IsHost) return;
                EntityPlayer p = ScPlayers.ByEntity(sender.entityId);
                if (p == null || p is EntityPlayerLocal || !ScNet.ClientMatches(p)) return;
                EntityAlive npc = ScNpc.Loaded(w, entityId) as EntityAlive;     // never forces a body still being built
                if (npc == null || npc.isEntityRemote) return;
                NetEntityDistributionEntry entry = w.entityDistributer != null ? w.entityDistributer.FindEntry(npc) : null;
                if (entry == null || !entry.trackedPlayers.Contains(p)) return;
                Look l = ScXnpc.IsBody(npc) ? Get(npc) : null;
                if (SendLook(p, npc, l)) Patches_Xnpc.Count(l != null ? "mp1-look-answered" : "mp1-look-answered-none");
            }
            catch (Exception e) { ScLog.Once("looks-request", e); }
        }

        /// <summary>
        /// Round MP1, server (Rebuild): a live body was rebuilt. When its look differs from the one last sent, every client the
        /// game sends the body to - and that said hello with SC's protocol - gets the new one. The game's own
        /// SendPacketToTrackedPlayers sends to every tracking player alike, so its entry's players are walked here instead.
        /// Nothing is sent, or noted, while no client is connected (single player, a host alone).
        /// </summary>
        internal static void LookChanged(EntityAlive npc)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                if (npc == null || npc.isEntityRemote || cm == null || !cm.IsServer || cm.Clients == null || cm.Clients.Count == 0) return;
                Look l = Get(npc);
                if (l == null) return;
                string wire = Wire(l), was;
                if (sentLook.TryGetValue(npc.entityId, out was) && was == wire) return;
                sentLook[npc.entityId] = wire;
                World w = ScCommunity.World;
                NetEntityDistributionEntry entry = w != null && w.entityDistributer != null ? w.entityDistributer.FindEntry(npc) : null;
                if (entry == null) return;
                int sent = 0;
                foreach (EntityPlayer p in entry.trackedPlayers)
                    if (p != null && !(p is EntityPlayerLocal) && ScNet.ClientMatches(p) && SendLook(p, npc, l)) sent++;
                if (sent == 0) return;
                Patches_Xnpc.Count("mp1-look-changed-sent");
                ScLog.Verbose("looks: body " + npc.entityId + "'s new look sent to " + sent + " client(s): " + Describe(l));
            }
            catch (Exception e) { ScLog.Once("looks-changed", e); }
        }

        /// <summary>Round MP1, server: one body's look (null: "none of SC's") to one remote player; notes what was sent.</summary>
        private static bool SendLook(EntityPlayer player, EntityAlive npc, Look l)
        {
            int id = npc.entityId, cls = npc.entityClass;
            string source = SourceOf(id);
            // the review's S1: a one-to-one send only seeds the record - it never stands for a broadcast, or a look that changed
            // since (a creator face a frame later) would read as already sent and the clients tracking the body keep the old one
            if (l != null && !sentLook.ContainsKey(id)) sentLook[id] = Wire(l);
            return ScNet.ToPlayer(player, () => NetPackageManager.GetPackage<NetPackageScLook>().Setup(id, cls, l, source), null);
        }

        // -- client --

        /// <summary>Round MP1, client (ForEntity): the server's look for this copy, and whether it came for this copy.</summary>
        private static Look ReceivedFor(Entity e, out bool fresh, out string source)
        {
            fresh = false;
            source = "";
            Received r;
            if (!received.TryGetValue(e.entityId, out r) || r.Class != e.entityClass) return null;
            fresh = r.Fresh;
            source = r.Source;
            return r.Look;
        }

        /// <summary>Round MP1, client (ForEntity): this copy waits for the server's look - asked by NetTick.</summary>
        private static void AskFor(int entityId)
        {
            HookUnloads();
            if (!asks.ContainsKey(entityId)) asks[entityId] = new Asked();
        }

        /// <summary>
        /// Round MP1, client (X17, CustomFaceRefusal): why a client's copy never takes a creator face - its look is the
        /// server's, by what the server sent for it.
        /// </summary>
        private static string ClientFaceRefusal(int entityId)
        {
            Received r;
            if (!received.TryGetValue(entityId, out r)) return "a client's copy: the server decides its look (not sent yet)";
            if (r.Look == null) return "a client's copy: the server has no look of SC's for it";
            return "a client's copy: its look is the server's (" + (r.Look.CreatorFace ? "a creator face, " : "") + r.Source + ")";
        }

        /// <summary>
        /// Round MP1, every frame on every machine (ModApi's GameUpdate): a client rebuilds one copy whose look came after it
        /// was built, and asks for the looks its copies wait for. Two counts read and out on the host, in single player and on
        /// a client with nothing waiting.
        /// </summary>
        public static void NetTick()
        {
            if (rebuilds.Count == 0 && asks.Count == 0) return;
            try
            {
                if (rebuilds.Count > 0)
                {
                    int id = rebuilds.Dequeue();
                    rebuildQueued.Remove(id);
                    RebuildReceived(id);
                }
                if (asks.Count > 0) SendAsks();
            }
            catch (Exception e) { ScLog.Once("looks-net-tick", e); }
        }

        /// <summary>
        /// Round MP1, client: the asks that are due (AsksPerFrame at most). Only once the server's hello is in: before it the
        /// server may run no SC or another protocol, and it has not heard ours (ScNet.ClientMatches is false there until it
        /// has). A server that does not send SC's looks drops every ask: each copy keeps its own look, as before MP1.
        /// </summary>
        private static void SendAsks()
        {
            if (!ScNet.IsClient) { asks.Clear(); return; }
            if (ScNet.ServerProtocol < 0) return;      // the hello not answered yet
            if (!ScNet.ServerMatches || !ScNet.ServerKnows<NetPackageScLookRequest>())
            {
                asks.Clear();
                ScLog.OnceOut("looks-ask-off", "looks: the server does not send SurvivorCommunity's looks (no SurvivorCommunity there, or another version) - "
                                               + "survivors here keep this machine's own looks");
                return;
            }
            float now = Time.time;
            netScratch.Clear();
            foreach (KeyValuePair<int, Asked> kv in asks) if (kv.Value.Due <= now) netScratch.Add(kv.Key);
            int sent = 0;
            for (int i = 0; i < netScratch.Count && sent < AsksPerFrame; i++)
            {
                int id = netScratch[i];
                Asked a = asks[id];
                if (a.Tries >= AskTries)
                {
                    asks.Remove(id);
                    Patches_Xnpc.Count("mp1-look-ask-gave-up");
                    ScLog.Verbose("looks: no answer from the server for body " + id + " after " + AskTries + " asks - it keeps this machine's look");
                    continue;
                }
                a.Tries++;
                a.Due = now + AskRetrySeconds;
                ScNet.Cm.SendToServer(NetPackageManager.GetPackage<NetPackageScLookRequest>().Setup(id));
                Patches_Xnpc.Count("mp1-look-asked");
                sent++;
            }
        }

        /// <summary>
        /// Round MP1, client (NetPackageScLook): the server's look for a body. Kept for the body's copies (marked validated:
        /// the server validated it, and this machine never corrects it); a copy already built from another look is queued for
        /// a rebuild. A body still being built (or not here yet: the look sent before the body) finds it at X1.
        /// </summary>
        internal static void OnLookReceived(int entityId, int entityClass, bool has, string lookCode, string gearCode, string source)
        {
            try
            {
                if (!ScNet.IsClient) return;
                asks.Remove(entityId);
                HookUnloads();
                Look l = null;
                if (has)
                {
                    l = new Look();
                    if (!l.Decode(lookCode))
                    {
                        Patches_Xnpc.Count("mp1-look-unreadable");
                        ScLog.Once("looks-unreadable", "looks: the server's look for body " + entityId + " could not be read ('" + lookCode + "') - it keeps this machine's");
                        return;
                    }
                    l.DecodeGear(gearCode);
                    l.Validated = true;
                }
                if (received.Count >= ReceivedCap) DropStale();
                received[entityId] = new Received { Look = l, Class = entityClass, Source = source ?? "", Fresh = true };
                Patches_Xnpc.Count(l != null ? "mp1-look-received" : "mp1-look-received-none");
                if (l == null) return;
                ScLog.OnceOut("looks-first-received", "looks: the server's looks arrive (the first: body " + entityId + ", " + Describe(l) + ")");
                ScLog.Verbose("looks: the server's look for body " + entityId + " (" + source + "): " + Describe(l));
                World w = ScCommunity.World;
                EntityAlive npc = w != null ? ScNpc.Loaded(w, entityId) as EntityAlive : null;
                if (npc == null || !npc.isEntityRemote || !ScXnpc.IsBody(npc) || npc.entityClass != entityClass) return;
                if (rebuildQueued.Add(entityId)) rebuilds.Enqueue(entityId);
            }
            catch (Exception e) { ScLog.Once("looks-received", e); }
        }

        /// <summary>Round MP1, client (NetTick): a loaded copy takes the server's look it is not wearing yet.</summary>
        private static void RebuildReceived(int entityId)
        {
            Received r;
            if (!received.TryGetValue(entityId, out r) || r.Look == null) return;
            World w = ScCommunity.World;
            EntityAlive npc = w != null ? ScNpc.Loaded(w, entityId) as EntityAlive : null;
            // a dead copy keeps what it wears: a rebuild under the ragdoll is not worth the risk
            if (npc == null || !npc.isEntityRemote || npc.IsDead() || !ScXnpc.IsBody(npc) || npc.entityClass != r.Class) return;
            Look cur;
            session.TryGetValue(entityId, out cur);
            if (ReferenceEquals(cur, r.Look)) return;                  // built from it already (the copy's own X1)
            if (cur != null && Wire(cur) == Wire(r.Look))
            {
                // the same look (an earlier copy's, sent again): nothing to rebuild
                session[entityId] = r.Look;
                sessionSource[entityId] = "server:" + r.Source;
                return;
            }
            ApplyReceived(npc, r.Look, r.Source);
        }

        /// <summary>
        /// Round MP1, client: a loaded copy takes the server's look - Apply's steps (the rig's sex kept, the archetype, the
        /// session look, the gear, one Rebuild, which paints it: Patches_Vanity reads the session look), but the armor written
        /// into the slots raw, as StageGear writes it before the first build. SyncGear's Equipment.SetSlotItem fires each
        /// piece's equip events, and on a client an effect one starts (a buff) is sent on to the server's real body; a
        /// client's copy wears its armor for the eye only.
        /// </summary>
        private static void ApplyReceived(EntityAlive npc, Look look, string source)
        {
            EModelSDCS m = npc.emodel as EModelSDCS;
            if (m == null) return;
            look.Male = m.isMale;               // the rig and animator are per sex: never flip it on a live entity
            m.archetype = BuildArchetype(look);
            session[npc.entityId] = look;
            sessionClass[npc.entityId] = ScCommunity.ClassName(npc);
            sessionSource[npc.entityId] = "server:" + source;
            if (!ScClassic.Wears(look)) RestageGear(npc, look);
            if (!ScClassic.Wears(look) || !ScClassic.Sync(npc, look)) Rebuild(npc);      // round CC1: garments once they are fitted
            Patches_Xnpc.Count("mp1-look-rebuilt");
            ScLog.Verbose("looks: body " + npc.entityId + " rebuilt with the server's look: " + Describe(look));
        }

        /// <summary>Round MP1, client: raw slot writes (no events) so the copy wears exactly the look's armor; empty slots cleared.</summary>
        private static void RestageGear(EntityAlive npc, Look look)
        {
            if (npc.equipment == null) return;
            try
            {
                ScClassic.Strip(npc);                         // round CC1
                Wanted(look, wantNames, wantQuality);
                for (int slot = 0; slot < 4; slot++)
                {
                    if (SameWorn(npc, slot, wantNames[slot], wantQuality[slot])) continue;
                    ItemValue iv = wantNames[slot].Length > 0 ? WornItem(npc, slot, wantNames[slot], wantQuality[slot]) : null;
                    npc.equipment.ItemGrid[slot] = iv != null ? new ItemStack(iv, 1) : ItemStack.Empty;
                }
                npc.equipment.ResetArmorGroups();
            }
            catch (Exception e) { ScLog.Once("looks-restage", e); }
        }

        /// <summary>Round MP1, client: the kept looks of bodies not loaded now are dropped (ReceivedCap reached).</summary>
        private static void DropStale()
        {
            netScratch.Clear();
            foreach (KeyValuePair<int, Received> kv in received) if (!kv.Value.Fresh) netScratch.Add(kv.Key);
            for (int i = 0; i < netScratch.Count; i++) received.Remove(netScratch[i]);
        }

        private static void HookUnloads()
        {
            World w = ScCommunity.World;
            if (w == null || ReferenceEquals(unloadHooked, w)) return;
            UnhookUnloads();
            w.EntityUnloadedDelegates += OnEntityUnloaded;          // World.unloadEntity: every removal, with its reason
            unloadHooked = w;
        }

        private static void UnhookUnloads()
        {
            if (unloadHooked != null) { try { unloadHooked.EntityUnloadedDelegates -= OnEntityUnloaded; } catch (Exception) { } }
            unloadHooked = null;
        }

        /// <summary>
        /// Round MP1, client: a copy left this machine; its question goes with it. Out of range (Unloaded) its look is kept for
        /// the next copy's first build, no longer fresh - that copy asks again unless the server's look comes first. Killed,
        /// despawned or removed, its look and this machine's notes of it go.
        /// </summary>
        private static void OnEntityUnloaded(Entity e, EnumRemoveEntityReason reason)
        {
            try
            {
                if ((object)e == null) return;
                int id = e.entityId;
                asks.Remove(id);
                Received r;
                if (reason == EnumRemoveEntityReason.Unloaded)
                {
                    if (received.TryGetValue(id, out r)) r.Fresh = false;
                    return;
                }
                if (!received.Remove(id) && !session.ContainsKey(id)) return;
                session.Remove(id);
                sessionClass.Remove(id);
                sessionSource.Remove(id);
                ScVanity.Forget(id);
            }
            catch (Exception ex) { ScLog.Once("looks-unloaded", ex); }
        }
    }

    /// <summary>
    /// Round MP1: the server's look of one of SC's bodies goes to a client before the body does (ScLooks.OnTrackStart).
    /// </summary>
    public static class Patches_LookNet
    {
        /// <summary>
        /// NetEntityDistributionEntry.updatePlayerEntity(player) is where the server starts sending an entity to a player:
        /// inside its range and not tracked yet, the player is added and the spawn package queued (NetEntityDistributionEntry
        /// .cs:111-144). This prefix makes vanilla's own test, term for term, and sends the look first: packages to one client
        /// leave in order on one channel, so the client has the look before it builds the body. It runs for every tracked
        /// entity and every player on each pass, so anything but an SCore V4 body is out at the first test, and a body already
        /// tracked at the second.
        /// </summary>
        [HarmonyPatch]
        public static class Patch_TrackStart
        {
            public static MethodBase Target()
            {
                return AccessTools.DeclaredMethod(typeof(NetEntityDistributionEntry), "updatePlayerEntity", new[] { typeof(EntityPlayer) });
            }

            [HarmonyPrepare]
            public static bool Prepare()
            {
                if (Target() != null) return true;
                ScLog.Warn("NetEntityDistributionEntry.updatePlayerEntity not found - a client builds each survivor first from its own look, then "
                           + "from the server's (game update?)");
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return Target(); }

            [HarmonyPrefix]
            public static void Prefix(NetEntityDistributionEntry __instance, EntityPlayer _ep)
            {
                Entity t = __instance.trackedEntity;
                if (!(t is EntityAliveSDXV4) || (object)_ep == null || _ep is EntityPlayerLocal) return;
                try
                {
                    if (__instance.trackedPlayers.Contains(_ep)) return;
                    // vanilla's range test, as it makes it
                    float dx = _ep.position.x - (float)(__instance.encodedPos.x / 32);
                    float dz = _ep.position.z - (float)(__instance.encodedPos.z / 32);
                    if (dx * dx + dz * dz > (float)(__instance.trackingDistanceThreshold * __instance.trackingDistanceThreshold)) return;
                    ScLooks.OnTrackStart(t, _ep);
                }
                catch (Exception e)
                {
                    ScLog.Once("looks-track-start", e);
                }
            }
        }
    }
}
