namespace SurvivorCommunity
{
    /// <summary>
    /// Round GE1 (2026-12-03; the user: "The mod quality should also roll by tier. Additionally, no NPC should ever spawn with a
    /// quality 6 item."): the one helper every SC spawn path takes an item's quality from.
    ///  - Cap: nothing SC gives an NPC it spawns comes in above MaxSpawnQuality (5) - weapons, their attachments, armor and
    ///    outfit pieces, work-kit tools. A 6 that turns up anyway (a config range up to 6, an older body's copy at a join) is
    ///    made a 5, counted (Patches_Xnpc's ge1-q6-capped, shown by sc xnpc; and Capped), logged once per kind and, with
    ///    DebugLogging, each time.
    ///  - Weapon and Attachment: a quality from WeaponQualityByTier for the NPC's tier, from a seed of who carries it and the
    ///    item, so a body SC re-creates for the same person gets the same; then Cap.
    /// Items a player handed an NPC never come here: their callers leave those alone. Pure arithmetic (no GameRandom), so the
    /// round's harness checks it by calling it.
    /// </summary>
    public static class ScGearQuality
    {
        /// <summary>The highest quality any item SC gives an NPC it spawns may have.</summary>
        public const int MaxSpawnQuality = 5;
        /// <summary>The seeds' salts: a weapon's, an attachment's (not the mod pick's, nor U1's kit or pair roll's).</summary>
        private const uint WeaponSalt = 0x47453157u, AttachmentSalt = 0x4745314Du;
        private static int capped;

        /// <summary>How many 6s were made 5s this session (sc loadout sim and sc gear sim print it).</summary>
        public static int Capped { get { return capped; } }

        /// <summary>
        /// The quality an NPC may spawn with: q, at least 1 and at most MaxSpawnQuality. what names the item's kind ("weapon",
        /// "armor piece", ...) for the log; who the NPC, for the DebugLogging line.
        /// </summary>
        public static int Cap(int q, string what, string who = null)
        {
            if (q < 1) return 1;
            if (q <= MaxSpawnQuality) return q;
            capped++;
            Patches_Xnpc.Count("ge1-q6-capped");
            ScLog.OnceOut("ge1-cap-" + what, "gear by tier (GE1): a Q" + q + " " + what + " came in at Q" + MaxSpawnQuality
                          + " - no NPC spawns with quality 6 (each one with DebugLogging; the count: ge1-q6-capped in sc xnpc)");
            ScLog.Verbose("gear by tier: " + (who ?? "an NPC") + "'s " + what + " Q" + q + " capped at Q" + MaxSpawnQuality);
            return MaxSpawnQuality;
        }

        /// <summary>A weapon's quality for this person (ScLoadout.ModWho) and item type at this tier (0..2), capped.</summary>
        public static int Weapon(int who, int type, int band, string whoName = null)
        {
            int min, max;
            ScConfig.WeaponQuality(band, out min, out max);
            return Cap(Roll(Seed(who, type, WeaponSalt), min, max), "weapon", whoName);
        }

        /// <summary>An attachment's quality: its slot on this person's weapon, at the weapon's tier band, capped.</summary>
        public static int Attachment(int who, int weaponType, int slot, int modType, int band, string whoName = null)
        {
            int min, max;
            ScConfig.WeaponQuality(band, out min, out max);
            uint s;
            unchecked { s = Seed(who, weaponType * 31 + slot, AttachmentSalt) ^ (uint)modType; }
            return Cap(Roll(Mix(s), min, max), "weapon attachment", whoName);
        }

        /// <summary>A number in [min, max] from a seed (max below min reads as min).</summary>
        public static int Roll(uint seed, int min, int max)
        {
            if (max <= min) return min;
            return min + (int)(seed % (uint)(max - min + 1));
        }

        /// <summary>A well-mixed seed from two numbers and a salt.</summary>
        public static uint Seed(int a, int b, uint salt)
        {
            unchecked
            {
                uint h = Mix(salt ^ (uint)a);
                return Mix(h + 0x9E3779B9u + (uint)b);
            }
        }

        /// <summary>MurmurHash3's 32-bit finalizer.</summary>
        private static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
