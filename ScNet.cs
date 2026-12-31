using System;
using System.Collections.Generic;
using System.IO;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MP0 (multiplayer, Stage 1): SC's network layer - the protocol number, the hello at join, and the one way to
    /// reach a player from the server.
    /// - The game matches mod packages by class name only (an unknown name disconnects; a changed layout under the same name
    ///   desyncs silently), so SC carries its own protocol number: bump Protocol whenever any NetPackageSc* read/write changes.
    /// - "Send to all" and SendToServer never reach the listen host's own player: ToPlayer runs the local handler for an
    ///   EntityPlayerLocal and sends to a remote one.
    /// - Packages capture their data in Setup; read/write run on network threads (write once per recipient), ProcessPackage
    ///   on the main thread.
    /// </summary>
    public static class ScNet
    {
        /// <summary>Bump on any change to a NetPackageSc* layout or meaning.</summary>
        public const int Protocol = 52;     // 1: MP0 (hello). 2: MP1 (NetPackageScState, NetPackageScLook, NetPackageScLookRequest). 3: MP2 (NetPackageScAction, NetPackageScResult, NetPackageScTalkContext). 4: MP3 (item stacks in actions, linked storage). 5: MP4 (NetPackageScMarkers, NetPackageScQuestOp, NetPackageScJournalReport, NetPackageScVoice, NetPackageScTell, NetPackageScOpenBoxes). 6: round mt1 (NetPackageScTalkContext version 2: held/closed, Linked; member.gearview). 7: MP5 (NetPackageScTalkContext version 3: the enclave block; NetPackageScVoice flag bit 6, FlagHordeRadio; the enc.*, radio.* and encremains.search ops). 8: MP6 (NetPackageScState version 2: the community id; per-community snapshots, markers and relation values). 9: MP7 (the derived block's mode=, role=, ownops=, cpl=; community.start and community.leave; personal records). 10: round db1 (community.disband; the derived block's dsb=, the window's Disband community). 11: round en1 (the derived block's encn.<id>= and encf.<id>=, the window's ENCLAVES tab). 12: round pv1 (packing values per piece: a client packs and opens bundles itself and stock.packed / stock.deposit see only units, so an older client would pack at the old values). 13: round IN4 (Influence reaches the players: the receiver's own inf= and infh=, the block's infp=, the replies' inf hints, the member panel's gear view vh= - the hers marks). 14: round FA1 (the new facilities: the derived block's faclv=, three new morale parts at the end of parts=, the Lounge's and the Latrine's actions through facility.do). 15: round KS1 (stove.repair; the Facilities tab's Campfire row became the Kitchen, kitchen in faclv=, and its feast and rationing buttons moved with it). 16: one release, rounds HM1, LG1, FA2a, FA2b, FA3a and FA3b - round HM1 (no package: the panels' places are each player's own file); round LG1 (recreation: a new morale part, Recreation, at the end of parts=; recreation in faclv=; the [community] keys recboost= and recday=; the Facilities tab's Recreation row and its three actions through facility.do); round FA2a (the Infirmary: infirmary in faclv=, its Treat everyone and Dry out actions through facility.do; the members' sick= and dryout=, the community's facday=); round FA2b (no new package or field: the posture is 0-XNPCCore's and reaches every machine and a late joiner by itself); round FA3a (the Gym and the Range in faclv= and the tab, the Gym's Sparring day through facility.do, the community's facday=); round FA3b (still 16 - FA3a and FA3b ship together and change no package: Target practice goes through facility.do (an action id), the bout records ride the same facday= (bout.<member id>:day), and the shots are vanilla's own effects packages). 17: one bump for rounds AS1 and BX1 (they ship together) - round BX1 (the facility areas: the op facility.area, the [community] key facbox=, the effective area as faclv='s field 7, which a 16 client would not read and so would test the old square); round AS1 (assigning members to the Gym and the Range: the members' train= (a gym session or a range assignment, read by the tab, the card and the busy gates), facility.do's third string (a pick's second step: what she trains), the Gym's and the Range's Assign actions). 18: round PB1 part 2 (NetPackageScBagHit: a punching bag's sway when hit, client to server and server to the clients near it; the members' train= may carry a gym session's or a bare record's last field, what she held before the bag's melee swap). 19: round LT1 (NetPackageScOwnClip: a clip of SC's own on a body - the latrine cleaner's - server to the clients near her; the members' train= may carry the latrine kind, latrine:...) 20: round GS1 (the op member.gesture through NetPackageScAction: the talk window's gesture asked of the server - member id, kind 1 opener, 2 agree, 3 refuse, 4 report; a 19 server would not know the op)
        // 21: round FT2 (2026-12-04, facility boosts and sessions in real time) - the [community] key recboost= carries each
        // boost's real seconds left (id:amount:Ns) where it carried the world time it ends, the derived block's new recleft=
        // carries their whole minutes left, a member's moodmods= may carry a real-time term (why:trait:amount:Ns: the pool
        // winner's), and train= carries a gym, bow or latrine session in real milliseconds (fields ending in "ms"). A 20 client
        // would read a running boost as none and a session's progress as world ticks, so the two must not meet.
        // 22: round BS1 (2026-12-05, bundle sizes per resource) - no package changed, but a bundle's units are now the server's
        // BundleUnits<Resource> (its blocks.xml reaches every client): a 21 client counts every bundle as 1, 2 or 3 units, so at
        // other sizes its packing, deposits, requests and gifts would miscount silently. The mismatch keeps it out.
        // 23: rounds RA1 and SA1 (2026-12-07, the roam area and the safe area) - the [community] key areabox= (the two boxes,
        // kind:x1,y1,z1,x2,y2,z2:edits as facbox=), a member's safe=1 (the safe area order, until All clear), and two ops through
        // NetPackageScAction: base.area (Owner access, as facility.area: save or reset a box) and base.safe (Community access, as
        // every member order: Everyone, All clear, one member, her All clear). A 22 client would drop both keys - its Facilities
        // tab without the two rows, its Members tab without the order - and a 22 server would not know the ops.
        // 24: round FB1 (2026-12-08, facility costs and upkeep) - the [community] keys facstop= (the rooms stopped for want of
        // their upkeep) and facstopw= (the stopped wells and dew collectors, x,y,z;...), both to clients; facility.do charges each
        // action's Influence price and takes two new action ids, scUiFacRepair and scUiFacRepairWater. A 23 client would drop both
        // keys - its tab and HUD would show a stopped room working, a stopped source making water - and would not offer Repair.
        // 25: round FB3 (2026-12-08, Boost Yields) - the op farm.boost through NetPackageScAction (ints: the day the presser saw;
        // strs: the fertilizer taken from their bag, ScItemTx) and the [community] key farmboost=day[:paid], to clients too (the
        // tab's "Already boosted today"). No package changed and no new mirror field. A 24 server would not know the op - the
        // bags would come back with "unknown action", but the mismatch keeps the two apart anyway.
        // 26: round RD1 (2026-12-09, lending a vehicle) - the op vehicle.lend through NetPackageScAction (ints: the car's entity id,
        // 1 lend or 0 stop; the server checks the owner, the community and the kind, stamps the car's own item value and sends
        // vanilla's sync flag 4) and the derived block's lent= (the community's lent cars for the Outposts tab). No package
        // changed. A 25 server would not know the op, and a 25 client would show no Lent cars row value.
        // 27: round RD2 (2026-12-09, vehicle supply runs) - the derived block's lent= gains a fifth field on a car out on a supply
        // run (the runner's name, escaped), and lists the cars checked out with a runner (in no vehicle list); vehicle.lend refuses
        // while someone sits in the driver's seat (scLendInUse) and stamps the lender's platform id. No package changed. A 26
        // client would drop every car on a run from its Lent cars row (it reads four fields only).
        // 28: round FV2 (2026-12-11, the home visit) - NetPackageScTalkContext version 4 (the facts' visit block: her stage, tier,
        // desperation, held favor, the verdict rows' recruit test, in the claim, party and guest room, who leads her, her verdict),
        // the ops visit.start, visit.verdict, escort.start and escort.stop through NetPackageScAction, and the prospects' new keys
        // stage=, tier=, desperate=, held=, refusedUntil= and metpos= in the mirror's text. A 27 client would read no visit block
        // (its rows would show the old favor flow the server refuses) and a 27 server would not know the ops.
        // 29: round FV3 (2026-12-11, the favors after the yes) - NetPackageScTalkContext version 5 (the facts' favor block: the
        // favor's round, the building's tier, a skill ask's items), favour.start's third argument (escort: "Mark it. Come with
        // me."), escort.start for a guest taking her clear on, favour.items' skill hint fitems= and favour.given's res -1, and
        // the prospects' new keys favorRound=, poiTier=, skill= and clearedTogether= (and favour=skill) in the mirror's text. A 28
        // client would read no favor block, see a skill ask as no favor at all and offer no escort row; a 28 server would send
        // no hint a 29 client's hand-over reads.
        // 30: rounds FV4 (2026-12-12, the keepsake and the enclave debt) and FV5 (2026-12-12, raider trouble), one
        // protocol for both.
        //   FV4: favour= keepsake (5) and debt (8) in the talk facts' favour byte and the mirror's text, with the
        //   prospects' new keys keepsake=, keepsakeSpot=, keepsakeTaken=, debt= and debtPaid= (keepsakeBy= is never
        //   sent to a client); the facts' skill text carries the keepsake's and the debt's state (ScFavorFv4.FactsText,
        //   no package change); favour.start's kinds 5 and 8 (a keepsake's escort argument as a clear's); the ops
        //   keepsake.take, keepsake.keeper, favor.keepsake and favor.debt through NetPackageScAction; the block
        //   scKeepsakeBox and the items scKeepsake*.
        //   FV5: FavourKind.Raiders (7) in the talk facts' favor byte (NetPackageScTalkContext keeps version 5: the
        //   building rides its PoiPos, size, name and tier), the op favor.raiders (her crew taken on: npc id, escort
        //   0/1), favour=raiders and raidBand= in the mirror's text, and the [band] keys hold= and favor= (a crew holed
        //   up for a favor).
        //   A 29 client would read all three kinds as no favor at all and offer no row for them; a 29 server would not
        //   know the ops.
        // 31: round FV6 (2026-12-12, find my partner) - favour= partner (6) in the talk facts' favour byte and the
        // mirror's text, with the prospects' new keys partnerClass=, partnerName=, partnerId=, partnerFound= and
        // partnerOf= (the partner's own guest record); the facts' skill text carries a partner favor's and a partner's
        // state (ScFavorPartner.FactsText, no package change); favour.start's kind 6 (her escort argument as a
        // clear's); escort.start for a partner found; the op favor.partner (verb 1 found, verb 2 both join) through
        // NetPackageScAction; the quest quest_scPartner; the partner's body carries the synced cvar sc_partner (the
        // review of 68f2de84: every machine hides the vanilla hire on them). A 30 client would read the kind as no
        // favor at all and the partner as a plain guest; a 30 server would not know the op.
        // 32: round TG1 (2026-12-15, met records, the base tour, goodbyes) - NetPackageScTalkContext version 6: kind 4
        // (TalkClosed) gains a flags byte (bit 0 the talk hold ends, bit 1 her goodbye may be said - any survivor, not only a
        // held member; the round's review: bit 2 the talk window with her closed), and a new kind 5 (Met: the player's
        // records of who they have met, server to client once per session and again after a rejoin; the review: a record's
        // flags bit 1 "take it as it is" and bit 2 "drop it", sc met's changes on the server); the op met.offer
        // through NetPackageScAction (a join row picked); NetPackageScVoice's KindTalk may carry a caption now (a goodbye with no
        // recording yet shows its words on the talker's machine). A 31 client would misread kind 4 and never get kind 5; a
        // 31 server would not know the op.
        // Still 32: round ME1 (2026-12-15, morale from other mods) changes no package - the derived block's new mextra= (the
        // add-on part of the Activity term, only while above 0) is text a 32 client without it ignores (it shows the whole
        // Activity term as the round of drinks), parts= keeps its layout, and sc_in_home is a vanilla cvar the server sets.
        // 33: round N352 (2026-12-16, 0-XNPCCore 3.5.02) changes no package, but the dialogs.xml the server sends now names a
        // requirement class of this build (ScStrangerHire, on 0-XNPCCore's Hire rows): a 32 client cannot resolve it, and
        // its dialog parsing stops at the first Hire row, losing every later dialog. The bump turns that silent loss into the
        // mismatch message (the round's review, M1; the same reasoning as round 22's bump with no package change).
        // 34: round MIL1 (2026-12-16, GRANITE: reputation and drops) - the op radio.mil.drop through NetPackageScAction (ints:
        // the radio's mode, x, y, z, then the category and the pick: a supply drop's resource number); radio.view's ints 10 and 11
        // (the Military tab's category and pick) and its new hints mo, mr, mb, mz, mq, mp, mpr, mpw, mpc, mk, mn; the
        // [community] keys milrep=, milfreeze=, milclock=, milpass=, milstat= (to clients too) and milcall= (server only). An
        // older client would ask for no military view and drop the keys (its tab without GRANITE); an older server would not
        // know the op.
        // Still 34: round MILv (2026-12-16, GRANITE's voice) - its lines are NetPackageScVoice radio lines (kind 6, tag "mil",
        // voice male_White_Granite, a Localization caption): no new kind, flag or field, so a 34 client from MIL1 reads them
        // correctly, finds no clip of that voice and drops them (its text tells are unchanged); the [community] key milcontact=
        // never goes to a client.
        // 35: round MIL2 (2026-12-16, GRANITE's daily contracts; reputation levels replace the bands) - NetPackageScQuestOp
        // kinds 8 (a contract's quest started: its community, slot, target, place and names) and 9 (closed), and
        // NetPackageScJournalReport's entry kind 4 (a contract's quest in the journal); the op radio.mil.contract through
        // NetPackageScAction (mode, x, y, z, slot, action, contract id, and from the journal the contract's community: ids are
        // per community, so kind 9 names it in 'to' and kind 8 in its first int); radio.view's new hints ko, kr, kw, km, and mb now carries
        // the level (1-4) where MIL1 sent the band (0-3); the [community] key milboard= (the day's board, to clients without
        // the takers' ids). A 34 client would read mb as a band one step off, never show the board, ignore kinds 8 and 9 (a
        // taken contract with no quest) and send no kind 4; a 34 server would not know the op.
        // 36: round MILi (2026-12-17, GRANITE's first contact through the stranded soldier) - the op mil.intro.thanks through
        // NetPackageScAction (the soldier's entity id: the dialog's thanks), radio.view's new hint mc (GRANITE's contact made:
        // the tab says nobody answers yet), the ScMarkers kind "mili" (the distress call) and the soldier's synced cvars
        // sc_soldier and sc_soldier_st (the dialog's phases on every machine). A 35 client would show the level and reputation
        // before contact, never pick the soldier's phases (his talk would offer the recruit rows) and never send the thanks;
        // a 35 server would not know the op. The scout's lines are NetPackageScVoice lines of the kinds already there (bark,
        // radio with tag "mil"); the [community] key milintro= never goes to a client.
        // 37: round PT2 (2026-12-17, play-test fixes part 2) - NetPackageScTell's text form (key "", one text argument: SC's
        // finished words, ScCommunity.Tell), so a remote player's machine shows every SC message where its own messages show (the
        // chat window, MessagesInChat) instead of vanilla's tooltip package; and the synced cvar sc_fight on a fight's zombies
        // (its community's id + 1: the compass and map marker, ScFightMarkers). A 36 client would show the text form as nothing
        // (an empty key) and never mark the zombies; the mismatch keeps them apart.
        // 38: round MIL3 (2026-12-18, GRANITE's weapon and vehicle drops) - radio.mil.drop and radio.view carry a string (string
        // 0: the vehicle's placeable item name; the server checks it against its own vehicle list), the view's hint mv (the
        // vehicle answered), the Weapons and Vehicle categories' picks (a weapon tier, a vehicle tier), the call kinds wpn and veh
        // in milcall= (a vehicle call's ninth field, its item) and their clocks milclock=wpn: and veh:. A 37 client would send no
        // vehicle and show Weapons and Vehicle as not on the list yet; a 37 server would refuse them; the mismatch keeps them apart.
        // 39: round VS1 (2026-12-19, the vehicle lineup and the Select Vehicle window) - radio.view's hints vl, vd and vp (the
        // server's vehicle lineup, the day it changes, its period; with the Vehicle category only) and the server's check of a
        // vehicle drop's vehicle against the lineup (scMilVehicleRotated), and none picked is no vehicle now (scMilVehicleNoPick).
        // A 38 client would cycle every vehicle its level opens and be refused for any outside the lineup; a 38 server would
        // send no lineup, so the window would have nothing to show; the mismatch keeps them apart.
        // 40: round MIL4 (2026-12-20, GRANITE's recon flyover and Overwatch soldier) - the ops radio.mil.recon,
        // radio.mil.overwatch and mil.ow.headback (the talk's Head back: the soldier's entity id; the review fixes, same round,
        // never shipped without it), radio.view's hints mrr and mor (recon's and Overwatch's ready flags) and mrl and mol (their
        // Support lines), the synced cvars sc_recon (a recon mark's community id + 1: the compass, map and on-screen marker,
        // ScMilRecon) and sc_milow on the Overwatch soldier (the dialog hides his hire, trade and gear rows and shows his
        // caller Head back), the clocks milclock=rcn: and ow:, and the server-only [community] key milow= (the loan). A 39
        // client would show Support as not on the list yet and never mark recon's targets; a 39 server would know none of the
        // ops; the mismatch keeps them apart.
        // 41: round MIL5 (2026-12-21, GRANITE's drone strike) - a new package, NetPackageScSound (a sound of SC's own at a place in
        // the world: the missile, to the clients near its target), the ops radio.mil.drone.aim (may the sender start aiming),
        // radio.mil.drone.look (would this column be refused: the ring's color) and radio.mil.drone (the strike on the column the
        // sender aims at, ints 4 and 5; the answer's hint aim), radio.view's hints mdr and mdl (the drone strike's ready flag and
        // its Support line), the clock milclock=drone: and the server-only [community] key mildrone= (a paid strike whose blast
        // is still to come). A 40 client would not know the package and show no drone strike; a 40 server would not know the
        // ops; the mismatch keeps them apart.
        // 42: round MIL5a (2026-12-21, the drone strike's bigger blast) - NetPackageScSound carries one more value, the scale of the
        // blast's look, and two names that are looks and no sounds (scDroneBlast, scDroneShow: ScDroneBlast). A 41 client
        // would read a message short of its last value and never show the look; a 41 server would send one a 42 client reads past.
        // 43: round FF1 (2026-12-22, friendly people warn before they turn) - no package of SC's changed, but what a player's hit on
        // someone friendly means did: the server cuts it and passes nothing on, the hitter's machine shows nothing of it, and a hit
        // that lands after all comes back to the hitter as the game's own NetPackageDamageEntity with 64 added to its MovementState
        // (ScFriendlyFire.Echo). A 42 client would show deaths and knockdowns that never happened, with no word that it is out of
        // date; a 43 client on a 42 server would find its first hit turning people who should have warned it.
        // 44: round MIL6 (2026-12-22, GRANITE's patrols) - NetPackageScTalkContext version 7 (the facts' patrol block: is this soldier's
        // patrol at peace with you, walking with you, and may your community have supplies, a walk or a contract of it), the ops
        // mil.pt.contract, mil.pt.seen, mil.pt.supply, mil.pt.walk and mil.pt.back (a soldier's entity id first), the soldiers' own
        // entity classes (scSoldierMale, scSoldierFemale: synced with the server's XML, known to be soldiers by ScXnpc.IsSoldierClass)
        // and the marker class sc_patrol. A 43 client would read the facts short, talk to a patrol as to any survivor and speak for
        // it in a resident's voice; a 43 server knows none of the ops; the mismatch keeps them apart.
        // 45: round PK1 (2026-12-22, DEPOSIT BUNDLES in the community window) - the op stock.depositall through NetPackageScAction
        // (ints: the bundles the sender carried, their units per Resource; the server adds those in the vehicles on that ground;
        // hints moved, units, cars, carb, busy). No package changed. A 44 server would not know the op: the sender's bundles come
        // back to them with no word why; the mismatch says so.
        // 46: round LC3 (2026-12-22, the radio is the land claim's) - no package changed, but the station a radio.* op names is a land
        // claim's position (it was a Radio Station block's), and a claim takes a power wire: a 45 client would send its old station
        // (refused as gone), and the game's own wire messages about a claim would find no connection on its side.
        // 47: round MIL6b (2026-12-23, a downed pilot to bring home) - milboard='s kind "pilot" with its pst and tat (a 46 client skips the
        // contract and shows the slot empty), NetPackageScQuestOp kind 8's twelfth int (the contract's stage; sent again it moves the
        // quest's marker), the op mil.pilot.talk and the block scPilotWreck. A 46 server knows neither the op nor the block.
        // 48: round EV1 (2026-12-24, random events) - NetPackageScTalkContext version 8 (the facts' event block: the line, its answers, a told
        // story's words for SC's own statements) and the op event.pick (the body, the event, the change it was picked on, the answer; strs:
        // what the player hands over, ScItemTx). A 47 client would show an event's people no line and no answer; a 47 server knows no op.
        // 49: round EV2 (2026-12-24, four more events) - no new layout: among the facts' event tokens are names now ({community}, {player},
        // {vehicle}), filled into the line and the answers. A 48 client would put them behind the line and show the braces.
        // 50: round EV3 (2026-12-24, three more events) - NetPackageScGive is new (items for a joined player's bag that answer nothing); a new entity class with its own data behind the game's (EntityScCrate: its loot
        // list), and GRANITE lines (mil.event.*) a 49 client has no words for.
        // 51: round CC1 (the Classic Clothing System) - a look's gear may carry ten garments behind the four pieces (Look.EncodeGear, in NetPackageScLook), the member panel's armor slots go to 13, and the gear view's va and vh with them; a 50 client would dress them in the game's armor.
        // 52: round SP2 (2026-12-31) - the derived block's shares= (an opened bundle's share per resource) in place of share=.

        /// <summary>This build's id (the assembly's module version id, short) - logged beside a protocol mismatch.</summary>
        public static readonly string Build = MakeBuild();

        /// <summary>Client only: the server's protocol from its hello (-1 = not heard yet; a server without SC never answers).</summary>
        public static int ServerProtocol = -1;
        public static string ServerBuild = "";
        /// <summary>Client only: the server runs SC with the same protocol.</summary>
        public static bool ServerMatches { get { return ServerProtocol == Protocol; } }

        /// <summary>Server only: each remote client's protocol by entity id, from its hello.</summary>
        private static readonly Dictionary<int, int> clientProtocol = new Dictionary<int, int>();
        private static bool helloSent;

        public static ConnectionManager Cm { get { return SingletonMonoBehaviour<ConnectionManager>.Instance; } }

        /// <summary>A client of a server (not single player, not the host).</summary>
        public static bool IsClient { get { ConnectionManager cm = Cm; return cm != null && cm.IsClient && !cm.IsServer; } }

        public static void Reset()
        {
            ServerProtocol = -1;
            ServerBuild = "";
            helloSent = false;
            clientProtocol.Clear();
        }

        private static string MakeBuild()
        {
            try { return typeof(ScNet).Assembly.ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8); }
            catch (Exception) { return "?"; }
        }

        /// <summary>
        /// Server side: delivers to one player - the local handler for the host's own player (no package can reach it), the
        /// package for a remote one. False when the player is neither (no client info: not logged in, or gone).
        /// </summary>
        public static bool ToPlayer(EntityPlayer player, Func<NetPackage> package, Action local)
        {
            try
            {
                if (player == null) return false;
                if (player is EntityPlayerLocal)
                {
                    if (local != null) local();
                    return true;
                }
                ConnectionManager cm = Cm;
                ClientInfo ci = cm != null && cm.Clients != null ? cm.Clients.ForEntityId(player.entityId) : null;
                if (ci == null || package == null) return false;
                NetPackage p = package();
                if (p == null) return false;
                ci.SendPackage(p);
                return true;
            }
            catch (Exception e)
            {
                ScLog.Once("net-toplayer", e);
                return false;
            }
        }

        /// <summary>
        /// Client: whether the server knows this package type (its id table, complete by the time the player spawns). A package
        /// the server has no id for must never be queued: the network writer thread throws on its id and the client is
        /// disconnected (the MP0 review's B1) - a vanilla server, or one with SurvivorCommunity from before MP0. Every SC package
        /// sent from a client goes through this test.
        /// </summary>
        public static bool ServerKnows<T>() where T : NetPackage
        {
            Type[] map = NetPackageManager.PackageMappings;
            return map != null && Array.IndexOf(map, typeof(T)) >= 0;
        }

        /// <summary>The client's hello, once per session when the local player first spawns on a server (not single player or the host).</summary>
        public static void OnLocalPlayerSpawned()
        {
            try
            {
                if (helloSent || !IsClient) return;
                helloSent = true;
                if (!ServerKnows<NetPackageScHello>())
                {
                    ServerProtocol = 0;
                    ScLog.Warn("the server has no SurvivorCommunity network layer (no SurvivorCommunity, or a version from before multiplayer) - SurvivorCommunity stays inactive here");
                    return;
                }
                Cm.SendToServer(NetPackageManager.GetPackage<NetPackageScHello>().Setup(Protocol, Build, false));
            }
            catch (Exception e)
            {
                ScLog.Once("net-hello-send", e);
            }
        }

        /// <summary>Server: a remote client's hello. Logs and tells on a mismatch, and answers with the server's own.</summary>
        internal static void OnClientHello(ClientInfo sender, int protocol, string build)
        {
            if (sender == null) return;
            // round MP6 (core): in the sender's community. Round MP6 (part N): the snapshot and derived block sent below are the
            // sender's community's (ScMirror.OnClientMatched scopes them to it itself)
            using (ScRegistry.Use(ScPlayers.CommunityOf(sender))) ClientHello(sender, protocol, build);
        }

        private static void ClientHello(ClientInfo sender, int protocol, string build)
        {
            clientProtocol[sender.entityId] = protocol;
            ScMet.ForgetPlayer(sender.entityId);       // the TG1 review's M1: a hello is a fresh session - his met records go to him again
            if (protocol != Protocol)
            {
                ScLog.Warn("player " + sender.playerName + " runs SurvivorCommunity protocol " + protocol + " (build " + build
                           + "), this server runs protocol " + Protocol + " (build " + Build + "): install the same SurvivorCommunity version on both");
                EntityPlayer p = ScPlayers.ByEntity(sender.entityId);
                // round MP4 (part: tells): this file's tells go by localization key (ScCommunity.TellKey / ScPlayers.TellCommunityKey), so each player reads them in their own language
                if (p != null) ScCommunity.TellKey(p, "scNetMismatch", "ui_denied");
            }
            else ScLog.Verbose("player " + sender.playerName + " runs SurvivorCommunity protocol " + protocol + " (build " + build + ")");
            sender.SendPackage(NetPackageManager.GetPackage<NetPackageScHello>().Setup(Protocol, Build, true));
            // round MP1: a client that speaks SC's protocol gets the community's data at once (after the answer, on the same channel)
            if (protocol == Protocol) ScMirror.OnClientMatched(sender);
        }

        /// <summary>Client: the server's answer.</summary>
        internal static void OnServerHello(int protocol, string build)
        {
            ServerProtocol = protocol;
            ServerBuild = build ?? "";
            if (protocol != Protocol)
                ScLog.Warn("the server runs SurvivorCommunity protocol " + protocol + " (build " + ServerBuild + "), this game runs protocol "
                           + Protocol + " (build " + Build + "): install the same SurvivorCommunity version on both");
            else ScLog.Out("server runs the same SurvivorCommunity protocol (" + Protocol + ")");
        }

        /// <summary>Server: whether this remote client said hello with SC's protocol (the host's own player always matches).</summary>
        public static bool ClientMatches(EntityPlayer p)
        {
            if (p == null) return false;
            if (p is EntityPlayerLocal) return true;
            int v;
            return clientProtocol.TryGetValue(p.entityId, out v) && v == Protocol;
        }

        /// <summary>Round MP1, server: the same for a remote client by its entity id (ScMirror's push walks the ClientInfo list).</summary>
        public static bool ClientMatches(int entityId)
        {
            int v;
            return clientProtocol.TryGetValue(entityId, out v) && v == Protocol;
        }

        /// <summary>
        /// Round MP5 (review R-m1), server: a remote client that said hello with another protocol. A client whose hello has not
        /// come yet (still loading in) is not one: it may well be able to use the radio.
        /// </summary>
        public static bool KnownMismatch(EntityPlayer p)
        {
            int v;
            return p != null && !(p is EntityPlayerLocal) && clientProtocol.TryGetValue(p.entityId, out v) && v != Protocol;
        }

        public static void ForgetClient(int entityId)
        {
            clientProtocol.Remove(entityId);
        }
    }

    /// <summary>
    /// Round MP0: SC's hello. Client to server once per session when the local player spawns (protocol, build); the server's
    /// answer back (reply = true). The game itself checks only package names, so this is how a version mismatch is caught.
    /// FROZEN LAYOUT (the review's N7): this package is what detects a layout change, so its own read/write never changes -
    /// anything new goes in other packages (an older peer would throw reading a longer hello and disconnect).
    /// </summary>
    public class NetPackageScHello : NetPackage
    {
        private int protocol;
        private string build = "";
        private bool reply;

        public NetPackageScHello Setup(int _protocol, string _build, bool _reply)
        {
            protocol = _protocol;
            build = _build ?? "";
            reply = _reply;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            BinaryReader r = _reader;
            protocol = r.ReadInt32();
            build = r.ReadString();
            reply = r.ReadBoolean();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter w = _writer;
            w.Write(protocol);
            w.Write(build ?? "");
            w.Write(reply);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                if (cm == null) return;
                if (cm.IsServer)
                {
                    if (!reply) ScNet.OnClientHello(Sender, protocol, build);
                }
                else if (reply) ScNet.OnServerHello(protocol, build);
            }
            catch (Exception e)
            {
                ScLog.Once("net-hello", e);
            }
        }
    }
}
