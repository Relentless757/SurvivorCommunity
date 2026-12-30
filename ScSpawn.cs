using System;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// One way to (re-)create the body of a survivor the community knows (migration design M3.5). Every site that puts a
    /// known survivor back into the world - a missing member called back, an outpost stand-in, a rescue stand-in, a
    /// runner's fresh body - comes through here, so the class, the look, the weapons and the name are handled the same way
    /// at every site:
    ///  - the class is the record's own (m.Class); a record never changes class in place. SurvivorCommunity's own survivor
    ///    classes are gone (decision D11), so a record of one of them - an old save's - finds no class and is not brought
    ///    back (ClassOf; ScRegistry.PreMigrationLine says why);
    ///  - the record's look is handed to the model while it is built: Patches_Xnpc's createModel prefix (X1) takes it
    ///    as ScLooks.Pending;
    ///  - the record's two weapons (m.Loadout) go to ScLoadout as Pending, so the new body carries the same pair, and
    ///    the rounds they last carried (m.Ammo) go with them instead of a new survivor's starting stack (ScAmmo);
    ///  - the record's name replaces the one the class rolled at construction (both NPC classes roll a random first
    ///    name and title from the class's Names / Titles);
    ///  - an XNPC member or stand-in loses XNPC's kill levels (decision D8; ScXnpc.StripLevels).
    /// Strangers (radio walk-ins, console spawns) use Create alone: a rolled look, the contact's pair or a rolled one, the
    /// class's own name.
    ///
    /// What each caller does afterwards (registry re-keying, its own cvars, spawner source, orders) stays with the caller.
    /// </summary>
    public static class ScSpawn
    {
        /// <summary>
        /// The class to re-create this survivor in: the record's own, while the game still defines it. False (and the
        /// caller gives up) when the record has no class or the class is gone - for example a save from before a class
        /// was removed, where spawning anything else would quietly turn the survivor into somebody new.
        /// </summary>
        public static bool ClassOf(Member m, out int classId)
        {
            classId = 0;
            if (m == null || string.IsNullOrEmpty(m.Class)) return false;
            classId = EntityClass.FromString(m.Class);
            return ScCommunity.ClassExists(classId);
        }

        /// <summary>
        /// Is this a friendly class that wears a look of ours - the community's XNPC survivors, the only friendly
        /// player-body classes since D11 - so that a stranger of it should be given a rolled look? (SC's raiders wear one
        /// too since M10, but are never friendly: they roll their own in ScLooks.ForEntity.)
        /// </summary>
        public static bool IsSurvivorBodyClass(string className)
        {
            return ScXnpc.IsSurvivorClass(className);
        }

        /// <summary>
        /// Creates (does not spawn) a framework NPC of the class, built wearing a copy of the look (null: the model
        /// resolves one itself, from the registry by id or a fresh roll) and carrying a copy of the pair (null, or a half:
        /// ScLoadout resolves or rolls the rest). known: the member this body is re-created for - it then starts with the
        /// rounds their record says they carry (ScAmmo), never a new survivor's starting stack; null for a genuinely new
        /// survivor (a radio walk-in, a console spawn). Null when the class does not make an SCore NPC. The pending values
        /// are always cleared again, so a failed creation cannot hand them to the next body built.
        /// Round 30 (streamer names): the body is marked for ScStreamerNames before the caller spawns it - a known survivor's
        /// keeps its name (Identify gives it the record's), a new one's may take a list name when it is spawned, kind (the log's
        /// word: "enclave", "drifter band", "radio contact" ...) saying what SC made it for.
        /// Round FX10 (review N1-N3): qualityWho - the quality seed of the person or stand-in the body is made for
        /// (ScLoadout.EnclaveWho, BandWho, MemberWho), so the copies its PostInit fills carry their attachments, not the new
        /// entity id's; own - the member whose own body this is, under a new id until the re-key, so its PostInit tiers it as
        /// hers (ScLoadout.PendingWho, PendingMember; her seed kept first, ScLoadout.KeepSeed).
        /// </summary>
        public static EntityAlive Create(int classId, Vector3 at, Vector3 rotation, Look look, Loadout loadout = null,
                                         Member known = null, string kind = null, int? qualityWho = null, Member own = null)
        {
            try
            {
                if (look != null)
                {
                    // round 32c (round 31 review L2): the record's own look is validated before the copy is taken, so an
                    // enclave's or a band's person (whose records were only ever corrected on the copy, again at every body)
                    // is fixed once, in the record the registry saves; the copy then carries Validated and is not fixed again
                    ScClassic.Record(look, EntityClass.GetEntityClassName(classId), own ?? known);      // round CC1: likewise the outfit
                    ScLooks.Validate(look, null, known != null ? known.Name : null);
                    ScLooks.Pending = look.Clone();
                    ScLooks.PendingName = known != null ? known.Name : null;   // round 31: the name for a hair color fix's log line
                }
                if (loadout != null) ScLoadout.Pending = loadout.Clone();
                if (known != null) { ScAmmo.PendingKnown = true; ScAmmo.PendingRecord = ScAmmo.Copy(known.Ammo); ScAmmo.PendingMags = known.Mags; }
                ScLoadout.PendingWho = qualityWho;
                if (own != null) { ScLoadout.KeepSeed(own); ScLoadout.PendingMember = own; }
                EntityAlive e = ScNpc.As(EntityFactory.CreateEntity(classId, at, rotation));
                if (e != null)
                {
                    if (known != null)
                    {
                        ScStreamerNames.Keep(e);
                        // round MIL6b: before the spawn - joined players near are told of the body then, name and all (Identify comes after). Not a
                        // raider's: its record has the title in the name, and a joined machine rolls the title again
                        if (!ScXnpc.IsRaiderClass(classId)) ScNpc.SetName(e, known.Name, "");
                    }
                    else ScStreamerNames.New(e, kind);
                }
                return e;
            }
            finally
            {
                ScLooks.Pending = null;
                ScLooks.PendingName = null;
                ScLoadout.Pending = null;
                ScLoadout.PendingWho = null;
                ScLoadout.PendingMember = null;
                ScAmmo.PendingKnown = false;
                ScAmmo.PendingRecord = null;
                ScAmmo.PendingMags = null;
            }
        }

        /// <summary>
        /// Makes a freshly spawned body this survivor: the registry name, and for one of the community's XNPC survivors
        /// that is a member or a stand-in (community) no XNPC kill levels.
        /// </summary>
        public static void Identify(EntityAlive e, Member m, bool community)
        {
            if (e == null || m == null) return;
            ScNpc.SetName(e, m.Name, "");             // the class rolled a random name at construction: this body IS the survivor
            if (community && ScXnpc.HasXnpcLevels(e)) ScXnpc.StripLevels(e);
        }

        /// <summary>
        /// The whole respawn: class, look, weapons, create, spawn into the world, name (and levels). Null when the class
        /// is gone or the factory made nothing; the caller then reports its own error.
        /// Round FX10: qualityWho, own - Create's (a person's or a stand-in's seed; the member whose own body it is).
        /// </summary>
        public static EntityAlive Body(World w, Member m, Vector3 at, Vector3 rotation, bool community, int? qualityWho = null,
                                       Member own = null)
        {
            int cid;
            if (w == null || !ClassOf(m, out cid)) return null;
            EntityAlive e = Create(cid, at, rotation, m.Look, m.Loadout, m, null, qualityWho, own);
            if (e == null) return null;
            w.SpawnEntityInWorld(e);
            Identify(e, m, community);
#if SC_V34
            // round R1 (review L2): a raider whose record weapon left its class's list rolls a new one - the record follows it
            if (ScBandits.TakeRefused(e.entityId))
            {
                Loadout lo = ScLoadout.Current(e);
                if (lo != null) m.Loadout = lo;
            }
#endif
            return e;
        }
    }
}
