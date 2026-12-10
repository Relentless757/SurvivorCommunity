using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using Platform;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round RD1, phase 1 (the resident driving study's method 1; the user's decisions 1-3 and 11): a player lends a vehicle
    /// of theirs to their community's supply runs from its E menu. Nothing drives a lent car yet - phase 2's vehicle runs will
    /// pick one; this round is the whitelist, its sync and its panel line.
    ///
    /// The stamp. A lent car carries "sc.lend" = "&lt;community id&gt;:&lt;guid&gt;" (round RD2: ":&lt;the lender's platform id&gt;" after it,
    /// vanilla's PlatformUserIdentifierAbs.CombinedString - a car that changed hands since no longer qualifies for a run; RD1's
    /// two-part stamps still read, with no lender to compare) in its own ItemValue's metadata
    /// (Vehicle.itemValue): vanilla saves it with the vehicle (vehicles.dat, an unloaded car's EntityCreationData), sends it to
    /// clients (EntityVehicle sync flag 4, the item stack; 0xC007 relays it), keeps it through "take" (the vehicle item) and a
    /// re-placing, and clones it. So SC stores nothing: the car is the record, and entity ids (which change on a re-place and
    /// can on a reload) never matter. The guid names this lending - phase 2's crash dedupe key (the study's 2.4).
    ///
    /// Who and what (the server checks every request; the menu only hides): the vehicle's owner - a vehicle with no owner
    /// is nobody's to lend (vanilla's IsOwner says yes to anyone for it; Roadworthy's unclaimed found vehicles have none,
    /// Opus review finding 1) - within Reach of it; to lend, in a community (not a PerPlayer/PerParty personal record); to
    /// stop lending, the owner always may, in a community or not, whichever community the stamp names (finding 3: an owner
    /// who left, or a car that changed hands, is never stuck with a stamp); 4+ wheel ground vehicles only (ScResidentDrive.KindOf: NPCCore's SdcsDriveRunner.KindOf, read
    /// for a drive with nobody aboard; round N35p) - the gyrocopter, the other aircraft and bikes are refused with a line of their own. The ResidentDrivers switch
    /// (Config/blocks.xml, default on) turns the command and the op off.
    ///
    /// The E menu (Patch_Commands, Patch_Allow, Patch_Activate). Vanilla builds an entity's commands once per instance
    /// (Entity.GetActivationCommands caches them) and fixes each label at construction
    /// (EntityActivationCommand: Localization.Get("entitycommand_" + id)), so the label "flips" as two commands, sclend
    /// ("Lend to supply runs") and scunlend ("Stop lending"), one of which AllowActivationCommand enables: the radial lists only
    /// the enabled ones and re-asks before it acts (XUiC_Radial.handleEntityCommand). Each machine reads its own synced copy of
    /// the car, so every client shows its own player the right one. Pressing either asks the server (ScActions: vehicle.lend,
    /// the sender is the package's player, never a number in it) with the intent (a toggle carries its intent: two presses
    /// from two stale menus give the same answer). The server sets or clears the stamp and sends sync flag 4.
    /// No vanilla EntityVehicle subclass overrides the three methods (3.5), and NPCCore patches none of them.
    /// AllowActivationCommand takes a ReadOnlySpan&lt;char&gt;: the postfix names the parameter (_commandName), never __args.
    ///
    /// The panel line (the Outposts tab's network rows: Lent cars, its tooltip one line per car). The server lists the cars
    /// stamped with the community's id from VehicleManager's active list (the stamp read off the car) and its unloaded list (the
    /// stamp read out of the saved entity bytes: UnloadedStamp), loaded or not and roughly where (meters and a compass word
    /// from home, else the map position). A client gets it in its community's derived block (lent=, ScMirror.BuildDerivedIn) - it
    /// has no unloaded vehicles of its own.
    /// </summary>
    public static class ScVehicleLend
    {
        /// <summary>The ItemValue metadata key: "&lt;community id&gt;:&lt;guid&gt;".</summary>
        public const string StampKey = "sc.lend";
        public const string Op = "vehicle.lend";
        /// <summary>The E-menu commands (their labels: entitycommand_sclend, entitycommand_scunlend).</summary>
        public const string CmdLend = "sclend", CmdUnlend = "scunlend";
        /// <summary>The radial icons (ui_game_symbol_ + this, vanilla's UIAtlas).</summary>
        public const string IconLend = "map_town", IconUnlend = "x";
        /// <summary>The derived block's key (ScMirror): the community's lent cars.</summary>
        public const string MirrorKey = "lent";
        /// <summary>A lend request from farther than this is refused (the E menu is pressed next to the car; vanilla's reach is about 5 m).</summary>
        public const float Reach = 12f;
        /// <summary>At most this many cars in lent= (the block stays small; the tooltip says how many more).</summary>
        public const int MaxListed = 12;
        private const float ListSeconds = 2f;

        // ------------------------------------------------------------------ the stamp ----

        /// <summary>
        /// A new stamp for community cid: its id, a fresh guid and (round RD2) the lender's platform id (CombinedString: no ':' in
        /// it - "Steam_..." or "EOS_..."), "" for none.
        /// </summary>
        internal static string NewStamp(int cid, string lender)
        {
            string s = cid.ToString(CultureInfo.InvariantCulture) + ":" + Guid.NewGuid().ToString("N");
            return !string.IsNullOrEmpty(lender) && lender.IndexOf(':') < 0 ? s + ":" + lender : s;
        }

        /// <summary>The stamp on an item value (a placed car's, or the vehicle item in a bag): its community and guid.</summary>
        public static bool TryStamp(ItemValue iv, out int community, out string guid)
        {
            string lender;
            return TryStamp(iv, out community, out guid, out lender);
        }

        /// <summary>Round RD2: the stamp with its lender ("" on an RD1 two-part stamp).</summary>
        public static bool TryStamp(ItemValue iv, out int community, out string guid, out string lender)
        {
            community = -1;
            guid = lender = "";
            string s;
            return iv != null && iv.Metadata != null && iv.TryGetMetadata(StampKey, out s) && Parse(s, out community, out guid, out lender);
        }

        /// <summary>The stamp on a vehicle in the world (any machine: a client's copy is synced by flag 4).</summary>
        public static bool TryStamp(EntityVehicle v, out int community, out string guid)
        {
            string lender;
            return TryStamp(v, out community, out guid, out lender);
        }

        /// <summary>Round RD2: the stamp on a vehicle in the world, with its lender ("" on an RD1 two-part stamp).</summary>
        public static bool TryStamp(EntityVehicle v, out int community, out string guid, out string lender)
        {
            community = -1;
            guid = lender = "";
            return v != null && v.vehicle != null && TryStamp(v.vehicle.itemValue, out community, out guid, out lender);
        }

        /// <summary>
        /// Round RD2: the stamp's lender still owns the car - true when the stamp names no lender (RD1's two parts) or names the
        /// owner (vanilla's Vehicle.OwnerId.CombinedString); false for a car that changed hands, or has no owner, since.
        /// </summary>
        public static bool LenderOwns(EntityVehicle v, string lender)
        {
            if (string.IsNullOrEmpty(lender)) return true;
            PlatformUserIdentifierAbs owner = v != null && v.vehicle != null ? v.vehicle.OwnerId : null;
            return owner != null && string.Equals(owner.CombinedString, lender, StringComparison.Ordinal);
        }

        /// <summary>"cid:guid" (RD1) or "cid:guid:lender" (round RD2): split on the first two colons.</summary>
        private static bool Parse(string s, out int community, out string guid, out string lender)
        {
            community = -1;
            guid = lender = "";
            if (string.IsNullOrEmpty(s)) return false;
            int i = s.IndexOf(':');
            if (i <= 0 || !int.TryParse(s.Substring(0, i), NumberStyles.Integer, CultureInfo.InvariantCulture, out community)) { community = -1; return false; }
            guid = s.Substring(i + 1);
            int j = guid.IndexOf(':');
            if (j >= 0)
            {
                lender = guid.Substring(j + 1);
                guid = guid.Substring(0, j);
            }
            if (guid.Length == 0) { community = -1; lender = ""; return false; }
            return true;
        }

        /// <summary>An unloaded car's stamp, read once per saved copy (the copy is replaced when the car loads and unloads again).</summary>
        private sealed class UnloadedStamp
        {
            public bool Has;
            public int Community = -1;
            public string Guid = "";
            public string Lender = "";          // round RD2
        }

        private static readonly ConditionalWeakTable<EntityCreationData, UnloadedStamp> unloaded = new ConditionalWeakTable<EntityCreationData, UnloadedStamp>();
        private static byte[] needle;

        /// <summary>
        /// The stamp of a car in VehicleManager's unloaded list. Its EntityCreationData holds the car's own Write
        /// (StreamModeWrite.Persistency, sync flags 0x400E: flag 4 is the item stack, then flag 8 the storage bag, ItemValue.Write with its metadata) as
        /// bytes; walking Entity.Write's whole layout to reach it would break at the next game update, so the bytes are searched
        /// for the metadata entry itself: the key as BinaryWriter writes a string (its 7-bit length, then UTF-8), the type tag
        /// TypedMetadataValue.TypeTag.String as an Int32 (3), then the value string. "sc.lend" is SC's own key, so the pattern
        /// is not found by chance; a value that does not parse as a stamp is no stamp. Cached per saved copy (weakly: the list
        /// drops a copy when the car loads).
        /// </summary>
        public static bool TryStamp(EntityCreationData ecd, out int community, out string guid)
        {
            string lender;
            return TryStamp(ecd, out community, out guid, out lender);
        }

        /// <summary>Round RD2: a saved car's stamp with its lender ("" on an RD1 two-part stamp) - ScRunCars' checked-out cars too.</summary>
        public static bool TryStamp(EntityCreationData ecd, out int community, out string guid, out string lender)
        {
            community = -1;
            guid = lender = "";
            if (ecd == null) return false;
            UnloadedStamp s = unloaded.GetValue(ecd, Scan);
            if (!s.Has) return false;
            community = s.Community;
            guid = s.Guid;
            lender = s.Lender;
            return true;
        }

        private static UnloadedStamp Scan(EntityCreationData ecd)
        {
            var s = new UnloadedStamp();
            try
            {
                MemoryStream ms = ecd.entityData;
                if (ms == null || ms.Length <= 0) return s;
                byte[] buf = ms.ToArray();
                // Opus review finding 2: the storage bag (flag 8) is written after the item stack and is the same bytes as
                // bagData - a taken lent car stored in this one carries "sc.lend" too, so the scan stops where the bag starts
                int end = buf.Length - (ecd.bagData != null ? (int)ecd.bagData.Length : 0);
                if (end <= 0) return s;
                if (needle == null)
                {
                    byte[] key = Encoding.UTF8.GetBytes(StampKey);
                    needle = new byte[1 + key.Length + 4];
                    needle[0] = (byte)key.Length;                      // < 128: one byte of 7-bit length
                    Array.Copy(key, 0, needle, 1, key.Length);
                    needle[1 + key.Length] = (byte)TypedMetadataValue.TypeTag.String;   // Int32, little-endian
                }
                for (int i = 0; i + needle.Length < end; i++)
                {
                    int j = 0;
                    while (j < needle.Length && buf[i + j] == needle[j]) j++;
                    if (j < needle.Length) continue;
                    int at = i + needle.Length, len = 0, shift = 0;
                    while (at < end && shift < 35)
                    {
                        byte b = buf[at++];
                        len |= (b & 0x7F) << shift;
                        if ((b & 0x80) == 0) break;
                        shift += 7;
                    }
                    if (len <= 0 || len > 128 || at + len > end) continue;
                    int c;
                    string g, lender;
                    if (Parse(Encoding.UTF8.GetString(buf, at, len), out c, out g, out lender))
                    {
                        s.Has = true;
                        s.Community = c;
                        s.Guid = g;
                        s.Lender = lender;
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-unloaded-stamp", e);
            }
            return s;
        }

        // ------------------------------------------------------------------ the E menu ----

        /// <summary>Vanilla's EntityVehicle.InitLocalActivationCommands(Action&lt;EntityActivationCommand&gt;) (protected; public in 3.5's publicized assembly).</summary>
        public static MethodBase CommandsTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityVehicle), "InitLocalActivationCommands", new[] { typeof(Action<EntityActivationCommand>) });
        }

        /// <summary>Vanilla's EntityVehicle.AllowActivationCommand(ReadOnlySpan&lt;char&gt;, EntityPlayerLocal).</summary>
        public static MethodBase AllowTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityVehicle), "AllowActivationCommand", new[] { typeof(ReadOnlySpan<char>), typeof(EntityPlayerLocal) });
        }

        /// <summary>Vanilla's EntityVehicle.OnEntityActivated(EntityActivationCommand, EntityPlayerLocal) (protected; public in 3.5's).</summary>
        public static MethodBase ActivateTarget()
        {
            return AccessTools.DeclaredMethod(typeof(EntityVehicle), "OnEntityActivated", new[] { typeof(EntityActivationCommand), typeof(EntityPlayerLocal) });
        }

        /// <summary>
        /// The pressing machine's player's community for the menu: the host reads the registry (a PerPlayer/PerParty personal
        /// record is none); a client its copy (ScRegistry.Ready) and ScCommunityView's Personal. cid: the community's id.
        /// </summary>
        private static bool LocalCommunity(EntityPlayerLocal player, out int cid)
        {
            cid = -1;
            if (player == null) return false;
            if (ScCommunity.IsHost)
            {
                if (!ScRegistry.Loaded || !ScPlayers.TryCommunityOf(player, out cid)) return false;
                CommunityState cs = ScCommunities.ById(cid);
                return cs != null && !(cs.Personal && ScMembership.Separate);
            }
            if (!ScRegistry.Ready || ScCommunityView.Take(player, false).Personal) return false;
            cid = ScRegistry.MirroredCommunity;
            return cid >= 0;
        }

        /// <summary>
        /// Whether the radial offers lend (or stop lending) on this vehicle to this machine's player: ResidentDrivers on, the car
        /// alive, owned and theirs (a vehicle with no owner shows neither: finding 1); "Lend to supply runs" while they are in a
        /// community and it does not carry their community's stamp (none, or another community's: lending it here replaces
        /// that); "Stop lending" while it carries any stamp, in a community or not (finding 3). Every kind of vehicle shows
        /// Lend - the server refuses a bike or an aircraft with a line that says why.
        /// </summary>
        private static bool Shows(EntityVehicle v, EntityPlayerLocal player, bool lend)
        {
            if (!ScConfig.ResidentDrivers || v == null || v.vehicle == null || v.IsDead() || v.vehicle.OwnerId == null
                || !v.LocalPlayerIsOwner()) return false;
            int stamped;
            string guid, lender;
            bool has = TryStamp(v, out stamped, out guid, out lender);
            if (!lend) return has;
            int cid;
            // round RD2: a stamp of this community from an earlier owner (the car changed hands) is no lending of theirs - Lend shows
            return LocalCommunity(player, out cid) && !(has && stamped == cid && LenderOwns(v, lender));
        }

        /// <summary>Both commands on every vehicle's menu (built once per vehicle; Patch_Allow decides which one shows).</summary>
        [HarmonyPatch]
        public static class Patch_Commands
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (CommandsTarget() != null) return true;
                    ScLog.Err("EntityVehicle.InitLocalActivationCommands(Action<EntityActivationCommand>) not found (game update?) - SurvivorCommunity's"
                              + " round RD1 Lend to supply runs is not on the vehicle's E menu");
                }
                catch (Exception e) { ScLog.Once("rd1-lend-bind-commands", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return CommandsTarget(); }

            [HarmonyPostfix]
            public static void Postfix(Action<EntityActivationCommand> _addCallback)
            {
                try
                {
                    if (_addCallback == null) return;
                    _addCallback(new EntityActivationCommand(CmdLend, IconLend));
                    _addCallback(new EntityActivationCommand(CmdUnlend, IconUnlend));
                }
                catch (Exception e)
                {
                    ScLog.Once("rd1-lend-commands", e);
                }
            }
        }

        /// <summary>Which of the two shows (Shows). Every other command is vanilla's answer, untouched.</summary>
        [HarmonyPatch]
        public static class Patch_Allow
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    if (AllowTarget() != null) return true;
                    ScLog.Err("EntityVehicle.AllowActivationCommand(ReadOnlySpan<char>, EntityPlayerLocal) not found (game update?) - SurvivorCommunity's"
                              + " round RD1 Lend to supply runs and Stop lending would both show on every vehicle, so their menu entries are off");
                }
                catch (Exception e) { ScLog.Once("rd1-lend-bind-allow", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return AllowTarget(); }

            /// <summary>The span is taken by its name (_commandName): Harmony's __args would box a ref struct, which cannot be.</summary>
            [HarmonyPostfix]
            public static void Postfix(EntityVehicle __instance, ReadOnlySpan<char> _commandName, EntityPlayerLocal _playerFocusing, ref bool __result)
            {
                bool ours = false;
                try
                {
                    bool lend = __instance.CommandIs(_commandName, CmdLend);         // vanilla's own compare (ordinal, on the span)
                    ours = lend || __instance.CommandIs(_commandName, CmdUnlend);
                    if (!ours) return;
                    __result = Shows(__instance, _playerFocusing, lend);
                }
                catch (Exception e)
                {
                    ScLog.Once("rd1-lend-allow", e);
                    if (ours) __result = false;                                         // vanilla's commands keep vanilla's answer
                }
            }
        }

        /// <summary>Pressing either one asks the server (vehicle.lend); vanilla's own handling never sees SC's two commands.</summary>
        [HarmonyPatch]
        public static class Patch_Activate
        {
            [HarmonyPrepare]
            public static bool Prepare()
            {
                try
                {
                    // the commands without their handler would do nothing when pressed: Patch_Allow's Prepare could not know, so this
                    // one's miss says it (the entries still show - MISSING PATCH names this target at start-up)
                    if (ActivateTarget() != null) return true;
                    ScLog.Err("EntityVehicle.OnEntityActivated(EntityActivationCommand, EntityPlayerLocal) not found (game update?) - SurvivorCommunity's"
                              + " round RD1 Lend to supply runs does nothing when pressed");
                }
                catch (Exception e) { ScLog.Once("rd1-lend-bind-activate", e); }
                return false;
            }

            [HarmonyTargetMethod]
            public static MethodBase TargetMethod() { return ActivateTarget(); }

            [HarmonyPrefix]
            public static bool Prefix(EntityVehicle __instance, EntityActivationCommand _command, EntityPlayerLocal _playerFocusing)
            {
                bool lend = string.Equals(_command.commandId, CmdLend, StringComparison.Ordinal);
                if (!lend && !string.Equals(_command.commandId, CmdUnlend, StringComparison.Ordinal)) return true;
                try
                {
                    Request(__instance, _playerFocusing, lend);
                }
                catch (Exception e)
                {
                    ScLog.Once("rd1-lend-activate", e);
                }
                return false;
            }
        }

        /// <summary>
        /// The press: vehicle.lend with the car's entity id and the intent (1 lend, 0 stop). The answer is told on this machine in
        /// its own language (the reply comes back to the pressing machine): done as TellKey with the car's class name as a LocArg
        /// ("{0} is lent to your community's supply runs."), a refusal as its key's text (ScActionsClaim.TellReply's way).
        /// </summary>
        private static void Request(EntityVehicle v, EntityPlayerLocal player, bool lend)
        {
            if (v == null || player == null) return;
            string cls = EntityClass.GetEntityClassName(v.entityClass);
            ScActions.Request(Op, new[] { v.entityId, lend ? 1 : 0 }, null, r =>
            {
                if (r == null) return;
                EntityPlayer to = ScCommunity.LocalPlayer ?? player;     // a client's answer can come after a respawn
                if (r.Ok && (r.Message == "scLendOn" || r.Message == "scLendOff")) ScCommunity.TellKey(to, r.Message, r.Sound, ScCommunity.LocArg(cls));
                else ScCommunity.Tell(to, r.Text, r.Sound);
            });
        }

        // ------------------------------------------------------------------ the server ----

        /// <summary>
        /// vehicle.lend (Community access: a personal record is refused by ScActions.WhyNot): ints the car's entity id and the
        /// intent (1 lend, 0 stop). The checks are the server's own, against its copy of the car: it exists, the sender stands
        /// within Reach, owns it (vanilla's rule) and is in a community, and - to lend - it is a 4+ wheel ground vehicle. Then the
        /// stamp is set (a fresh guid) or cleared, and sync flag 4 sends the car's item stack to every client. A repeat (already
        /// lent, already not) answers done without a change.
        /// </summary>
        [ScAction(Op, ScActionAccess.Anyone)]       // finding 3: stopping needs no community; the handler checks lending's
        public static void Handle_Lend(EntityPlayer sender, ScActionArgs args, ScActionReply reply)
        {
            if (!ScConfig.ResidentDrivers) { reply.Fail("scLendDisabled"); return; }
            World w = ScCommunity.World;
            EntityVehicle v = w != null ? w.GetEntity(args.Int(0, -1)) as EntityVehicle : null;
            bool lend = args.Int(1, 1) != 0;
            if (v == null || v.IsDead() || v.vehicle == null) { reply.Fail("scLendGone"); return; }
            if (sender == null || (sender.position - v.position).sqrMagnitude > Reach * Reach) { reply.Fail("scLendFar"); return; }
            PlatformUserIdentifierAbs uid = UserOf(sender);
            if (uid == null || v.vehicle.OwnerId == null || !v.IsOwner(uid)) { reply.Fail("scLendNotOwner"); return; }
            int cid;
            CommunityState cs = ScPlayers.TryCommunityOf(sender, out cid) ? ScCommunities.ById(cid) : null;
            if (cs == null || (cs.Personal && ScMembership.Separate)) cid = -1;   // no community: only stopping is allowed
            // round RD2 (the RD1 follow-up): never while someone sits in the driver's seat - a player driving it has the car's fuel
            // and health on their own machine, and the sync below (flag 4, the item stack) would reset them there; a resident at the
            // wheel of a run's car is mid-drive
            if (v.GetAttached(0) != null) { reply.Fail("scLendInUse"); return; }
            ItemValue iv = v.vehicle.itemValue;
            int stamped;
            string guid, lender;
            bool has = TryStamp(v, out stamped, out guid, out lender);
            string car = EntityClass.GetEntityClassName(v.entityClass);
            if (lend)
            {
                if (cid < 0) { reply.Fail("scNoCommunity"); return; }
                switch (ScResidentDrive.KindOf(v))
                {
                    case ScResidentDrive.Kind.Gyro: reply.Fail("scLendGyro"); return;
                    case ScResidentDrive.Kind.OtherAircraft: reply.Fail("scLendAircraft"); return;
                    case ScResidentDrive.Kind.Bike: reply.Fail("scLendBike"); return;
                }
                // a vehicle with no placeable item (a modded one, Vehicle.MakeItemValue found none) writes an empty item value:
                // its stamp would never be saved
                if (iv == null || iv.IsEmpty()) { reply.Fail("scLendCannot"); ScLog.Out(car + " (" + v.entityId + ") cannot be lent: it has no vehicle item to carry the stamp (round RD1)"); return; }
                if (has && stamped == cid && LenderOwns(v, lender) && !string.IsNullOrEmpty(lender)) { reply.Done("scLendOn"); return; }
                // round RD2: the stamp names its lender (a two-part RD1 stamp, or one from an earlier owner, is replaced)
                if (has) ScRunCars.OnUnlent(v, guid);           // round RD2 (review 9, N1): its old guid goes - a copy SC still holds is let go
                iv.SetMetadata(StampKey, NewStamp(cid, uid.CombinedString));
            }
            else
            {
                if (!has) { reply.Done("scLendOff"); return; }
                ScRunCars.OnUnlent(v, guid);                   // round RD2 (review 9, N1): as above
                iv.Metadata.Remove(StampKey);
            }
            v.SendSyncData(4);
            Forget();
            ScLog.Out(sender.PlayerDisplayName + (lend ? " lent " : " stopped lending ") + car + " (entity " + v.entityId + ") "
                      + (lend ? "to" : "from") + " community " + cid + (lend && has && stamped != cid ? " (it was lent to community " + stamped + ")" : "")
                      + (!lend && stamped != cid ? " (its stamp was community " + stamped + "'s)" : "") + " - round RD1");
            reply.Done(lend ? "scLendOn" : "scLendOff");
        }

        /// <summary>The sender's platform id as vanilla's vehicle owner is: this machine's own player's, else the client's (ClientInfo.InternalId).</summary>
        internal static PlatformUserIdentifierAbs UserOf(EntityPlayer p)
        {
            if (p == null) return null;
            if (p is EntityPlayerLocal) return PlatformManager.InternalLocalUserIdentifier;
            ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            ClientInfo ci = cm != null && cm.Clients != null ? cm.Clients.ForEntityId(p.entityId) : null;
            return ci != null ? ci.InternalId : null;
        }

        // ------------------------------------------------------------------ the panel ----

        /// <summary>
        /// One lent car as the panel shows it: its entity class (localized where shown), loaded or not, and where (x, z). Round RD2:
        /// Runner - the name of the runner whose supply run has it ("" for none); a checked-out car (ScRunCars: no car in the world)
        /// is listed not loaded, where her walk on paper is.
        /// </summary>
        public struct LentCar
        {
            public string Class;
            public bool Loaded;
            public int X, Z;
            public string Runner;
        }

        private static readonly Dictionary<int, List<LentCar>> lists = new Dictionary<int, List<LentCar>>();
        private static readonly Dictionary<int, float> listedAt = new Dictionary<int, float>();
        private static readonly List<LentCar> none = new List<LentCar>();

        /// <summary>A lend or a stop: the next panel read lists again (the host's own window shows the change at once).</summary>
        private static void Forget()
        {
            lists.Clear();
            listedAt.Clear();
        }

        /// <summary>World start and shutdown.</summary>
        public static void Reset()
        {
            Forget();
        }

        /// <summary>
        /// Server/host: community cid's lent cars, loaded ones first - VehicleManager's active list (the stamp off the car) and its
        /// unloaded list (UnloadedStamp). Kept ListSeconds (the window and the mirror both ask). The list is shared: do not keep it.
        /// </summary>
        internal static List<LentCar> LentOf(int cid)
        {
            List<LentCar> l;
            float at;
            float now = Time.unscaledTime;
            if (lists.TryGetValue(cid, out l) && listedAt.TryGetValue(cid, out at) && now - at < ListSeconds) return l;
            l = new List<LentCar>();
            try
            {
                VehicleManager vm = VehicleManager.Instance;
                if (vm != null)
                {
                    int c;
                    string g;
                    var seen = new HashSet<string>(StringComparer.Ordinal);       // round RD2: what the vehicle lists hold
                    for (int i = 0; i < vm.vehiclesActive.Count; i++)
                    {
                        EntityVehicle v = vm.vehiclesActive[i];
                        if (v == null || !TryStamp(v, out c, out g) || c != cid) continue;
                        seen.Add(g);
                        l.Add(new LentCar { Class = EntityClass.GetEntityClassName(v.entityClass), Loaded = true, X = Mathf.RoundToInt(v.position.x), Z = Mathf.RoundToInt(v.position.z), Runner = ScRunCars.RunnerOf(cid, g) });
                    }
                    for (int i = 0; i < vm.vehiclesUnloaded.Count; i++)
                    {
                        EntityCreationData e = vm.vehiclesUnloaded[i];
                        if (e == null || !TryStamp(e, out c, out g) || c != cid) continue;
                        seen.Add(g);
                        l.Add(new LentCar { Class = EntityClass.GetEntityClassName(e.entityClass), Loaded = false, X = Mathf.RoundToInt(e.pos.x), Z = Mathf.RoundToInt(e.pos.z), Runner = ScRunCars.RunnerOf(cid, g) });
                    }
                    ScRunCars.AddCheckedOut(cid, seen, l);          // round RD2: the cars out with a runner, in no vehicle list
                }
            }
            catch (Exception e)
            {
                ScLog.Once("rd1-lent-list", e);
            }
            lists[cid] = l;
            listedAt[cid] = now;
            return l;
        }

        /// <summary>
        /// Server, ScMirror.BuildDerivedIn (cid's scope): lent= - "count|class:loaded:x:z;..." for at most MaxListed cars, the
        /// positions to 10 m (a car driven about changes the block once per 10 m, not every frame); "" with none (no key). Round
        /// RD2 (protocol 27): a car on a supply run adds ":runner" (her name, escaped).
        /// </summary>
        internal static string MirrorValue(int cid)
        {
            List<LentCar> l = LentOf(cid);
            if (l.Count == 0) return "";
            var sb = new StringBuilder();
            sb.Append(l.Count.ToString(CultureInfo.InvariantCulture)).Append('|');
            for (int i = 0; i < l.Count && i < MaxListed; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(ScCommunityView.Escape(l[i].Class)).Append(':').Append(l[i].Loaded ? '1' : '0').Append(':')
                  .Append(Ten(l[i].X)).Append(':').Append(Ten(l[i].Z));
                if (!string.IsNullOrEmpty(l[i].Runner)) sb.Append(':').Append(ScCommunityView.Escape(l[i].Runner));   // round RD2
            }
            return sb.ToString();
        }

        // 10 m: the re-check showed 50 m on the map grid reads a car 5 m from home as tens of meters away on a client
        private static string Ten(int v) { return (Mathf.RoundToInt(v / 10f) * 10).ToString(CultureInfo.InvariantCulture); }

        /// <summary>A client: its copy's lent= back into cars; total: the server's count (more than listed past MaxListed).</summary>
        private static List<LentCar> FromMirror(out int total)
        {
            total = 0;
            string s = ScMirror.Str(MirrorKey);
            if (string.IsNullOrEmpty(s)) return none;
            var l = new List<LentCar>();
            int bar = s.IndexOf('|');
            if (bar <= 0 || !int.TryParse(s.Substring(0, bar), NumberStyles.Integer, CultureInfo.InvariantCulture, out total)) return none;
            foreach (string part in s.Substring(bar + 1).Split(';'))
            {
                string[] f = part.Split(':');
                int x, z;
                if ((f.Length != 4 && f.Length != 5) || (f[1] != "0" && f[1] != "1")       // round RD2: a fifth, the runner
                    || !int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
                    || !int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) continue;
                l.Add(new LentCar { Class = ScCommunityView.Unescape(f[0]), Loaded = f[1] == "1", X = x, Z = z, Runner = f.Length == 5 ? ScCommunityView.Unescape(f[4]) : "" });
            }
            return l;
        }

        /// <summary>The window's cars on this machine: the host's own list (its player's community, the scope the window reads in), a client's copy.</summary>
        private static List<LentCar> ForWindow(out int total)
        {
            if (ScCommunity.IsHost)
            {
                if (!ScRegistry.Loaded) { total = 0; return none; }
                List<LentCar> l = LentOf(ScRegistry.CurrentId);
                total = l.Count;
                return l;
            }
            return FromMirror(out total);
        }

        /// <summary>
        /// The Lent cars row's value ({netlent}): "none", the one car and where, or how many and how many loaded. "" before the
        /// community is known, and with ResidentDrivers off.
        /// </summary>
        internal static string RowText()
        {
            if (!ScConfig.ResidentDrivers) return Localization.Get("scUiLentOff");
            if (!ScRegistry.Ready) return "";
            int total;
            List<LentCar> l = ForWindow(out total);
            if (total == 0) return Localization.Get("scUiLentNone");
            if (total == 1 && l.Count == 1) return CarLine(l[0]);
            int loaded = 0;
            for (int i = 0; i < l.Count; i++) if (l[i].Loaded) loaded++;
            return string.Format(Localization.Get("scUiLentMany"), total, loaded);
        }

        /// <summary>The row's tooltip ({netlenttip}): what lending is for, then one line per car (and how many more past MaxListed).</summary>
        internal static string TipText()
        {
            if (!ScConfig.ResidentDrivers) return Localization.Get("scUiLentOffTip");
            if (!ScRegistry.Ready) return "";
            int total;
            List<LentCar> l = ForWindow(out total);
            var sb = new StringBuilder(Localization.Get(total == 0 ? "scUiLentTipNone" : "scUiLentTip"));
            for (int i = 0; i < l.Count && i < MaxListed; i++) sb.Append('\n').Append(CarLine(l[i]));
            int more = total - Math.Min(l.Count, MaxListed);
            if (more > 0) sb.Append('\n').Append(string.Format(Localization.Get("scUiLentMore"), more));
            return sb.ToString();
        }

        /// <summary>
        /// "4x4 Truck, 40 m north of home" / "4x4 Truck (not loaded), 1200 m southeast of home" (the map position with no home).
        /// Round RD2: a car on a supply run says whose ("4x4 Truck (on Wes's supply run), 600 m east of home").
        /// </summary>
        private static string CarLine(LentCar c)
        {
            string name = Localization.Get(c.Class);
            if (!string.IsNullOrEmpty(c.Runner)) return string.Format(Localization.Get("scUiLentCarRun"), name, Where(c.X, c.Z), c.Runner);
            return string.Format(Localization.Get(c.Loaded ? "scUiLentCar" : "scUiLentCarUnloaded"), name, Where(c.X, c.Z));
        }

        /// <summary>
        /// Roughly where: meters and a compass word from home (ScFacilityTab.Where: the outposts' own words, scUiOpDistFmt, or
        /// "at home"), else vanilla's map position (ValueDisplayFormatters.WorldPos, as the map shows it).
        /// </summary>
        private static string Where(int x, int z)
        {
            string w = ScFacilityTab.Where(new Vector3i(x, 0, z));
            return w.Length > 0 ? w : ValueDisplayFormatters.WorldPos(new Vector3(x, 0f, z), " ");
        }
    }
}
