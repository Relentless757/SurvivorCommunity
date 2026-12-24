using System;
using System.IO;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MP2 (part M): the talk context (ScTalkContext). Both directions, one byte saying which of five it is (three before round mt1):
    ///   0 Open   client to server: a talk with an NPC opened on the client. The server rolls the profile and the favour (the
    ///            side effects a dialog requirement had on the host), and answers with 1.
    ///   1 Facts  server to that client: what the dialog's requirements need for this NPC that the client's copy of the registry
    ///            lacks (ScTalkFacts) - the recruit verdict, the home, the favour, the POI verdict, a band's answers.
    ///   2 Close  server to a client: close your favour quest for this prospect (the favour is shared: whoever joins them, a
    ///            death or a grudge ends everyone else's copy - the E 4.4 decision).
    ///   round mt1 (part H): a remote talker's talk hold (ScWork.HoldForRemote: the server links a member to the client whose
    ///   talk opened, and says so in the facts' Linked flag):
    ///   3 Held   client to server: its talk with this member is still open (ScWork.TalkOpen on its own windows, or within its
    ///            grace after they closed) - about once a second (ScWork.RemoteBeat).
    ///   4 TalkClosed client to server: its talk with her is over (ScWork.RemoteClosed): the server ends the hold. Round TG1:
    ///            or its talk window with any survivor closed and she may say a goodbye (ScGoodbyes) - the flags say which.
    ///   round TG1:
    ///   5 Met    server to a client: that player's records of who they have met (ScMet), once per session; the client keeps
    ///            them in step itself from then on.
    /// Layout (all little-endian, BinaryWriter):
    ///   byte   version      6 (round TG1: kind 4's flags, kind 5; 5 since round FV3: the facts' favor block; 4 since round
    ///                       FV2: the facts' visit block; 3 since round MP5: the facts' enclave block; 2 since round mt1: kinds
    ///                       3 and 4, the facts' Linked bit; 1 before)
    ///   byte   kind         0 | 1 | 2 | 3 | 4 | 5
    ///   int32  id           the NPC's entity id (0, 1, 3, 4), the prospect id (2), or 0 (5)
    ///   kind 0: byte flags  bit 0: this player's journal holds this NPC's POI favour quest past its clearing
    ///   kind 2: bool completed
    ///   kind 3: byte flags  bit 0: the talk window with her is open (the hold's cap clock restarts)
    ///   kind 4: nothing more before version 6 (a hold's end); version 6: byte flags - bit 0 the talk hold ends (ScWork.RemoteClosed),
    ///           bit 1 her goodbye may be said (ScGoodbyes.OnRemoteClose), bit 2 the talk window with her closed (the TG1 review's
    ///           S3: the server's record of a remote talk open, ScTalkContext.RemoteTalkOpen)
    ///   kind 5: uint16 n, then per record: string who (e&lt;entity id&gt; / b&lt;band id&gt;), byte flags (bit 0: an offer made; bit 1:
    ///           take it as it is, bit 2: drop it - sc met's changes on the server, the TG1 review's NIT),
    ///           uint64 talked, uint64 seen, uint64 away (world times; at most ScMet.MaxSync records)
    ///   kind 1 (ScTalkFacts):
    ///     byte   flags      bit 0 Recruit, 1 HasHome, 2 Started, 3 Done, 4 PoiCleared, 5 Linked (round mt1: the server linked her
    ///                       to you for this talk - her Owner cvar is on its way)
    ///     string recruitWhy (a localization key or "")
    ///     byte   favour     FavourKind (0: no prospect)
    ///     string name       the prospect's name
    ///     int32  poiX, poiY, poiZ, poiWidth, poiDepth
    ///     string poiName, poiWhy
    ///     int32  itemCategory, itemCount, encPerson
    ///     byte   band       0 none, 1 wary, 2 trusted
    ///     byte   bandCome   0 not offered, 1 yes, 2 no
    ///     string bandWhere, bandJoinFacts, bandName, bandLeader (text in the server's language: MP4 moves tells to keys)
    ///     int32  bandCount
    ///     round MP5 (part E), version 3: one of an enclave's people (ScTalkFacts.Enc*; ScEncFacts.Fill):
    ///     int32  encFlags   ScTalkFacts.Enc* bits; 0: not an enclave body, and nothing more follows
    ///     int32  encId
    ///     string standing, kind
    ///     string enlistWhy, recruitWhy, giftWhy, joinWhy (the server's part of each greyed row's reason, its language; "" passes)
    ///     int32  enlistCost
    ///     int32  reqId
    ///     string reqState, reqKind, reqStage
    ///     int32  reqRes, reqUnits
    ///     string foundRow
    ///     byte   search     0 none, 1 alive and waiting, 2 following
    ///     bool   hasWhere, then (when true) float x, y, z: where their leader is
    ///     byte   n tokens, then per token: string token, string key (localized on the client), string text (the server's words)
    ///     round FV2, version 4: the home visit (ScTalkFacts.Visit*; ScVisit.FillFacts), after the enclave block:
    ///     byte   stage      Prospect.Stage (VisitStage), 255: no prospect
    ///     byte   tier       1-3, 0 unknown
    ///     byte   flags      bit 0 desperate, 1 held favor, 2 VisitOk (CanRecruit, roster left out), 3 in the home's claim,
    ///                       4 0-XNPCCore's party has room, 5 room for one more visitor, 6 hired (a leader or an owner:
    ///                       ScCommunity.HiredBy; the review's N4, a bit of this same byte, so still version 4), 7
    ///                       cleared together (round FV3's option H1: Prospect.ClearedTogether, a bit of this same
    ///                       byte, so still version 5)
    ///     int32  guestCount, guestCap
    ///     int32  escortBy   the player she comes with (entity id), 0 none
    ///     byte   verdict    ScVisit.Verdict* for the talker, 0 none
    ///     round FV3, version 5: the favors after the yes (ScFavorRoll), after the visit block:
    ///     byte   favorRound Prospect.FavorRound (0: an older roll's rows)
    ///     byte   poiTier    the building's difficulty tier, 0 unknown
    ///     string skill      a skill ask's items, "name:count,name:count" ("" for any other favor)
    ///     (favour above may be 4, FavourKind.Skill; an older client reads it as no favor it knows - the protocol bump keeps
    ///     one out anyway). Round FV4: or 5 and 8, FavourKind.Keepsake and Debt - their state in skill
    ///     (ScFavorFv4.FactsText), a keepsake's building in the poi fields. Round FV5: or 7, FavourKind.Raiders - the
    ///     crew's building in the poi fields and poiTier. No new field for either, so still version 5 (protocol 30
    ///     keeps a 29 client out)
    ///     round MIL6, version 7: a GRANITE patrol's soldier (ScMilPatrol.TalkFacts), after the favor block:
    ///     byte   patrol     0 not one at peace with the talker, 1 at peace, 2 walking with the talker, 3 walking with another
    ///     byte   may        bit 0 supplies, 1 a walk, 2 a contract
    /// Everything is captured in Setup*; write() only copies (it runs once per recipient on a network thread).
    /// </summary>
    public class NetPackageScTalkContext : NetPackage
    {
        public const byte KindOpen = 0, KindFacts = 1, KindClose = 2;
        /// <summary>Round mt1 (part H): a remote talker's hold - the client's heartbeat and its close.</summary>
        public const byte KindHeld = 3, KindTalkClosed = 4;
        /// <summary>Round TG1: a client's records of who it has met (ScMet), server to client.</summary>
        public const byte KindMet = 5;
        /// <summary>Round TG1: kind 4's flags - the talk hold ends; her goodbye may be said; the talk window with her closed (the TG1 review's S3).</summary>
        public const byte ClosedHold = 1, ClosedGoodbye = 2, ClosedTalk = 4;
        private const byte Version = 8;     // round EV1: 8 (the event block, after the patrol block); round MIL6: 7 (the patrol block, after the favor block); round mt1 (part H): 2 (kinds 3, 4 and the facts' Linked bit); round MP5 (part E): 3 (the facts' enclave block); round FV2: 4 (the visit block); round FV3: 5 (the favor block); round TG1: 6 (kind 4's flags, kind 5)
        /// <summary>A string is cut to this many characters (names and the band's facts are far shorter).</summary>
        private const int MaxString = 512;
        /// <summary>Round MP5 (part E): at most this many enclave line tokens (the server sends about 15).</summary>
        private const int MaxTokens = 40;

        private byte kind;
        private int id;
        private byte openFlags;
        private bool completed;
        private ScTalkFacts facts;
        /// <summary>Round TG1: kind 5's records (copies: write() runs on a network thread).</summary>
        private System.Collections.Generic.List<ScMetRecord> met;

        public NetPackageScTalkContext SetupOpen(int npcId, bool journalDone)
        {
            kind = KindOpen;
            id = npcId;
            openFlags = (byte)(journalDone ? 1 : 0);
            return this;
        }

        public NetPackageScTalkContext SetupFacts(ScTalkFacts f)
        {
            kind = KindFacts;
            facts = f != null ? f.Copy() : new ScTalkFacts();
            id = facts.Npc;
            return this;
        }

        public NetPackageScTalkContext SetupClose(int prospectId, bool _completed)
        {
            kind = KindClose;
            id = prospectId;
            completed = _completed;
            return this;
        }

        /// <summary>Round mt1 (part H), client: the talk with this member is still open (dialog: its talk window with her).</summary>
        public NetPackageScTalkContext SetupHeld(int npcId, bool dialog)
        {
            kind = KindHeld;
            id = npcId;
            openFlags = (byte)(dialog ? 1 : 0);
            return this;
        }

        /// <summary>Round mt1 (part H), client: the talk with this member is over. Round TG1: flags - ClosedHold, ClosedGoodbye.</summary>
        public NetPackageScTalkContext SetupTalkClosed(int npcId, byte flags = ClosedHold)
        {
            kind = KindTalkClosed;
            id = npcId;
            openFlags = flags;
            return this;
        }

        /// <summary>Round TG1, server: a player's records of who they have met (copied now, at most ScMet.MaxSync).</summary>
        public NetPackageScTalkContext SetupMet(System.Collections.Generic.IList<ScMetRecord> records)
        {
            kind = KindMet;
            id = 0;
            met = new System.Collections.Generic.List<ScMetRecord>();
            if (records != null)
                for (int i = 0; i < records.Count && met.Count < ScMet.MaxSync; i++)
                {
                    ScMetRecord r = records[i];
                    if (r != null) met.Add(new ScMetRecord { Player = r.Player, Who = r.Who, Talked = r.Talked, Seen = r.Seen, Away = r.Away, Offered = r.Offered, Sync = r.Sync });
                }
            return this;
        }

        private static string Cut(string s)
        {
            if (s == null) return "";
            return s.Length > MaxString ? s.Substring(0, MaxString) : s;
        }

        public override void read(PooledBinaryReader _reader)
        {
            BinaryReader r = _reader;
            byte version = r.ReadByte();      // version (3 since round MP5): a later layout bumps ScNet.Protocol as well
            kind = r.ReadByte();
            id = r.ReadInt32();
            if (kind == KindOpen || kind == KindHeld) { openFlags = r.ReadByte(); return; }     // round mt1 (part H): Held's flags
            if (kind == KindClose) { completed = r.ReadBoolean(); return; }
            if (kind == KindTalkClosed) { openFlags = version >= 6 ? r.ReadByte() : ClosedHold; return; }   // round mt1 (part H); round TG1: its flags
            if (kind == KindMet) { met = ReadMet(r); return; }                                 // round TG1
            var f = new ScTalkFacts { Npc = id };
            byte flags = r.ReadByte();
            f.Recruit = (flags & 1) != 0;
            f.HasHome = (flags & 2) != 0;
            f.Started = (flags & 4) != 0;
            f.Done = (flags & 8) != 0;
            f.PoiCleared = (flags & 16) != 0;
            f.Linked = (flags & 32) != 0;     // round mt1 (part H)
            f.RecruitWhy = Cut(r.ReadString());
            f.Favour = r.ReadByte();
            f.Name = Cut(r.ReadString());
            int x = r.ReadInt32(), y = r.ReadInt32(), z = r.ReadInt32();
            f.PoiPos = new Vector3i(x, y, z);
            f.PoiWidth = r.ReadInt32();
            f.PoiDepth = r.ReadInt32();
            f.PoiName = Cut(r.ReadString());
            f.PoiWhy = Cut(r.ReadString());
            f.ItemCategory = r.ReadInt32();
            f.ItemCount = r.ReadInt32();
            f.EncPerson = r.ReadInt32();
            f.Band = r.ReadByte();
            f.BandCome = r.ReadByte();
            f.BandWhere = Cut(r.ReadString());
            f.BandJoinFacts = Cut(r.ReadString());
            f.BandName = Cut(r.ReadString());
            f.BandLeader = Cut(r.ReadString());
            f.BandCount = r.ReadInt32();
            if (version >= 3) ReadEnclave(r, f);      // round MP5 (part E)
            if (version >= 4) ReadVisit(r, f);        // round FV2
            if (version >= 5) ReadFavor(r, f);        // round FV3
            if (version >= 7)                         // round MIL6: a GRANITE patrol's soldier - the state, then what may be asked (1 supplies, 2 a walk, 4 a contract)
            {
                f.Patrol = r.ReadByte();
                byte may = r.ReadByte();
                f.PatrolSupplies = (may & 1) != 0;
                f.PatrolWalk = (may & 2) != 0;
                f.PatrolWork = (may & 4) != 0;
            }
            if (version >= 8) ReadEvent(r, f);        // round EV1
            facts = f;
        }

        /// <summary>Round TG1: kind 5's records (see the layout).</summary>
        private static System.Collections.Generic.List<ScMetRecord> ReadMet(BinaryReader r)
        {
            int n = r.ReadUInt16();
            var list = new System.Collections.Generic.List<ScMetRecord>(Math.Min(n, ScMet.MaxSync));
            for (int i = 0; i < n; i++)
            {
                var rec = new ScMetRecord { Who = Cut(r.ReadString()) };
                byte flags = r.ReadByte();
                rec.Offered = (flags & 1) != 0;
                rec.Sync = (byte)(flags & (ScMet.SyncReplace | ScMet.SyncForget));       // the TG1 review's NIT (sc met's changes)
                rec.Talked = r.ReadUInt64();
                rec.Seen = r.ReadUInt64();
                rec.Away = r.ReadUInt64();
                if (i < ScMet.MaxSync) list.Add(rec);
            }
            return list;
        }

        /// <summary>Round TG1: kind 5's records (see the layout).</summary>
        private static void WriteMet(BinaryWriter w, System.Collections.Generic.List<ScMetRecord> list)
        {
            int n = list != null ? Math.Min(list.Count, ScMet.MaxSync) : 0;
            w.Write((ushort)n);
            for (int i = 0; i < n; i++)
            {
                ScMetRecord rec = list[i] ?? new ScMetRecord();
                w.Write(Cut(rec.Who));
                w.Write((byte)((rec.Offered ? 1 : 0) | (rec.Sync & (ScMet.SyncReplace | ScMet.SyncForget))));
                w.Write(rec.Talked);
                w.Write(rec.Seen);
                w.Write(rec.Away);
            }
        }

        /// <summary>Round FV2: the facts' visit block (see the layout).</summary>
        private static void ReadVisit(BinaryReader r, ScTalkFacts f)
        {
            f.VisitStage = r.ReadByte();
            f.VisitTier = r.ReadByte();
            byte flags = r.ReadByte();
            f.VisitDesperate = (flags & 1) != 0;
            f.VisitHeld = (flags & 2) != 0;
            f.VisitOk = (flags & 4) != 0;
            f.VisitInZone = (flags & 8) != 0;
            f.EscortRoom = (flags & 16) != 0;
            f.GuestRoom = (flags & 32) != 0;
            f.VisitHired = (flags & 64) != 0;
            f.ClearedTogether = (flags & 128) != 0;      // round FV3 (option H1): a bit of this same byte, so still version 5
            f.GuestCount = r.ReadInt32();
            f.GuestCap = r.ReadInt32();
            f.EscortBy = r.ReadInt32();
            f.Verdict = r.ReadByte();
        }

        /// <summary>Round FV3: the facts' favor block (see the layout).</summary>
        private static void ReadFavor(BinaryReader r, ScTalkFacts f)
        {
            f.FavorRound = r.ReadByte();
            f.PoiTier = r.ReadByte();
            f.SkillItems = Cut(r.ReadString());
        }

        /// <summary>Round FV3: the facts' favor block (see the layout).</summary>
        private static void WriteFavor(BinaryWriter w, ScTalkFacts f)
        {
            w.Write((byte)Math.Max(0, Math.Min(255, f.FavorRound)));
            w.Write((byte)Math.Max(0, Math.Min(255, f.PoiTier)));
            w.Write(Cut(f.SkillItems));
        }

        /// <summary>Round FV2: the facts' visit block (see the layout).</summary>
        private static void WriteVisit(BinaryWriter w, ScTalkFacts f)
        {
            w.Write((byte)Math.Max(0, Math.Min(255, f.VisitStage)));
            w.Write((byte)Math.Max(0, Math.Min(255, f.VisitTier)));
            byte flags = 0;
            if (f.VisitDesperate) flags |= 1;
            if (f.VisitHeld) flags |= 2;
            if (f.VisitOk) flags |= 4;
            if (f.VisitInZone) flags |= 8;
            if (f.EscortRoom) flags |= 16;
            if (f.GuestRoom) flags |= 32;
            if (f.VisitHired) flags |= 64;
            if (f.ClearedTogether) flags |= 128;        // round FV3 (option H1)
            w.Write(flags);
            w.Write(f.GuestCount);
            w.Write(f.GuestCap);
            w.Write(f.EscortBy);
            w.Write((byte)Math.Max(0, Math.Min(255, f.Verdict)));
        }

        /// <summary>Round MP5 (part E): the facts' enclave block (see the layout).</summary>
        private static void ReadEnclave(BinaryReader r, ScTalkFacts f)
        {
            f.EncFlags = r.ReadInt32();
            if (f.EncFlags == 0) return;
            f.EncId = r.ReadInt32();
            f.EncStanding = Cut(r.ReadString());
            f.EncKind = Cut(r.ReadString());
            f.EncEnlistWhy = Cut(r.ReadString());
            f.EncRecruitWhy = Cut(r.ReadString());
            f.EncGiftWhy = Cut(r.ReadString());
            f.EncJoinWhy = Cut(r.ReadString());
            f.EncEnlistCost = r.ReadInt32();
            f.EncReqId = r.ReadInt32();
            f.EncReqState = Cut(r.ReadString());
            f.EncReqKind = Cut(r.ReadString());
            f.EncReqStage = Cut(r.ReadString());
            f.EncReqRes = r.ReadInt32();
            f.EncReqUnits = r.ReadInt32();
            f.EncFoundRow = Cut(r.ReadString());
            f.EncSearch = r.ReadByte();
            f.EncHasWhere = r.ReadBoolean();
            if (f.EncHasWhere) f.EncWhere = new UnityEngine.Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            int n = r.ReadByte();
            var list = new System.Collections.Generic.List<ScEncToken>(Math.Min(n, MaxTokens));
            for (int i = 0; i < n; i++)
            {
                var t = new ScEncToken { Token = Cut(r.ReadString()), Key = Cut(r.ReadString()), Text = Cut(r.ReadString()) };
                if (i < MaxTokens) list.Add(t);
            }
            f.EncTokens = list;
        }

        /// <summary>Round MP5 (part E): the facts' enclave block (see the layout).</summary>
        private static void WriteEnclave(BinaryWriter w, ScTalkFacts f)
        {
            w.Write(f.EncFlags);
            if (f.EncFlags == 0) return;
            w.Write(f.EncId);
            w.Write(Cut(f.EncStanding));
            w.Write(Cut(f.EncKind));
            w.Write(Cut(f.EncEnlistWhy));
            w.Write(Cut(f.EncRecruitWhy));
            w.Write(Cut(f.EncGiftWhy));
            w.Write(Cut(f.EncJoinWhy));
            w.Write(f.EncEnlistCost);
            w.Write(f.EncReqId);
            w.Write(Cut(f.EncReqState));
            w.Write(Cut(f.EncReqKind));
            w.Write(Cut(f.EncReqStage));
            w.Write(f.EncReqRes);
            w.Write(f.EncReqUnits);
            w.Write(Cut(f.EncFoundRow));
            w.Write((byte)Math.Max(0, Math.Min(255, f.EncSearch)));
            w.Write(f.EncHasWhere);
            if (f.EncHasWhere)
            {
                w.Write(f.EncWhere.x);
                w.Write(f.EncWhere.y);
                w.Write(f.EncWhere.z);
            }
            System.Collections.Generic.List<ScEncToken> list = f.EncTokens;
            int n = list != null ? Math.Min(list.Count, MaxTokens) : 0;
            w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                ScEncToken t = list[i] ?? new ScEncToken();
                w.Write(Cut(t.Token));
                w.Write(Cut(t.Key));
                w.Write(Cut(t.Text));
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter w = _writer;
            w.Write(Version);
            w.Write(kind);
            w.Write(id);
            if (kind == KindOpen || kind == KindHeld) { w.Write(openFlags); return; }     // round mt1 (part H): Held's flags
            if (kind == KindClose) { w.Write(completed); return; }
            if (kind == KindTalkClosed) { w.Write(openFlags); return; }                  // round mt1 (part H); round TG1: its flags
            if (kind == KindMet) { WriteMet(w, met); return; }                          // round TG1
            ScTalkFacts f = facts ?? new ScTalkFacts();
            byte flags = 0;
            if (f.Recruit) flags |= 1;
            if (f.HasHome) flags |= 2;
            if (f.Started) flags |= 4;
            if (f.Done) flags |= 8;
            if (f.PoiCleared) flags |= 16;
            if (f.Linked) flags |= 32;        // round mt1 (part H)
            w.Write(flags);
            w.Write(Cut(f.RecruitWhy));
            w.Write((byte)Math.Max(0, Math.Min(255, f.Favour)));
            w.Write(Cut(f.Name));
            w.Write(f.PoiPos.x);
            w.Write(f.PoiPos.y);
            w.Write(f.PoiPos.z);
            w.Write(f.PoiWidth);
            w.Write(f.PoiDepth);
            w.Write(Cut(f.PoiName));
            w.Write(Cut(f.PoiWhy));
            w.Write(f.ItemCategory);
            w.Write(f.ItemCount);
            w.Write(f.EncPerson);
            w.Write((byte)Math.Max(0, Math.Min(255, f.Band)));
            w.Write((byte)Math.Max(0, Math.Min(255, f.BandCome)));
            w.Write(Cut(f.BandWhere));
            w.Write(Cut(f.BandJoinFacts));
            w.Write(Cut(f.BandName));
            w.Write(Cut(f.BandLeader));
            w.Write(f.BandCount);
            WriteEnclave(w, f);               // round MP5 (part E)
            WriteVisit(w, f);                 // round FV2
            WriteFavor(w, f);                 // round FV3
            w.Write((byte)Math.Max(0, Math.Min(255, f.Patrol)));                       // round MIL6
            w.Write((byte)((f.PatrolSupplies ? 1 : 0) | (f.PatrolWalk ? 2 : 0) | (f.PatrolWork ? 4 : 0)));
            WriteEvent(w, f);                 // round EV1
        }

        // ---- round EV1: the event block ----
        //     byte   state      ScEventTalk.State...; 0: no event's person and no story to tell
        //     byte   n          a told story's words for SC's own statements: n times statement id, text key
        //     string goto       where the ordinary talk goes on (state 4), else ""
        //     and only with an event or a story (byte 1):
        //     int32  id, seq    the event and the count of its changes (a pick names both)
        //     string line, voice; byte leave
        //     byte   n          added behind the line: n times token, key, text
        //     byte   n          the answers: n times id, flags (1 open, 2 closes the talk), key, give, int32 count, why
        private const int MaxEventLines = 32, MaxEventRows = 9, MaxGive = 8000;

        private static void WriteEvent(BinaryWriter w, ScTalkFacts f)
        {
            w.Write((byte)Math.Max(0, Math.Min(255, f.EventState)));
            int n = f.EventLines != null ? Math.Min(MaxEventLines, f.EventLines.Count) : 0;
            w.Write((byte)n);
            if (n > 0) foreach (System.Collections.Generic.KeyValuePair<string, string> kv in f.EventLines) { if (n-- <= 0) break; w.Write(Cut(kv.Key)); w.Write(Cut(kv.Value)); }
            w.Write(Cut(f.EventGoto));
            w.Write((byte)(f.EventId > 0 ? 1 : 0));
            if (f.EventId <= 0) return;
            w.Write(f.EventId);
            w.Write(f.EventSeq);
            w.Write(Cut(f.EventLine));
            w.Write(Cut(f.EventVoice));
            w.Write((byte)(f.EventLeave ? 1 : 0));
            n = Math.Min(MaxEventRows, f.EventTokens.Count);
            w.Write((byte)n);
            for (int i = 0; i < n; i++) { ScEncToken t = f.EventTokens[i]; w.Write(Cut(t.Token)); w.Write(Cut(t.Key)); w.Write(Cut(t.Text)); }
            n = Math.Min(MaxEventRows, f.EventRows.Count);
            w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                ScEventRow q = f.EventRows[i];
                w.Write(q.Id);
                w.Write((byte)((q.Open ? 1 : 0) | (q.Ends ? 2 : 0)));
                w.Write(Cut(q.Key));
                w.Write(q.Give != null && q.Give.Length > MaxGive ? q.Give.Substring(0, MaxGive) : q.Give ?? "");        // a list of items: longer than any text
                w.Write(q.Count);
                w.Write(Cut(q.Why));
            }
        }

        private static void ReadEvent(BinaryReader r, ScTalkFacts f)
        {
            f.EventState = r.ReadByte();
            int n = r.ReadByte();
            if (n > 0) f.EventLines = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < n; i++) { string k = Cut(r.ReadString()); f.EventLines[k] = Cut(r.ReadString()); }
            f.EventGoto = Cut(r.ReadString());
            if (r.ReadByte() == 0) return;
            f.EventId = r.ReadInt32();
            f.EventSeq = r.ReadInt32();
            f.EventLine = Cut(r.ReadString());
            f.EventVoice = Cut(r.ReadString());
            f.EventLeave = r.ReadByte() != 0;
            n = r.ReadByte();
            for (int i = 0; i < n; i++) f.EventTokens.Add(new ScEncToken { Token = Cut(r.ReadString()), Key = Cut(r.ReadString()), Text = Cut(r.ReadString()) });
            n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                var q = new ScEventRow { Id = r.ReadByte() };
                byte flags = r.ReadByte();
                q.Open = (flags & 1) != 0;
                q.Ends = (flags & 2) != 0;
                q.Key = Cut(r.ReadString());
                q.Give = r.ReadString();
                if (q.Give.Length > MaxGive) q.Give = q.Give.Substring(0, MaxGive);
                q.Count = r.ReadInt32();
                q.Why = Cut(r.ReadString());
                f.EventRows.Add(q);
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                if (cm == null) return;
                if (cm.IsServer)
                {
                    // round MP6 (core): in the sender's community
                    using (ScRegistry.Use(ScPlayers.CommunityOf(Sender)))
                    {
                        // a client sends only Open, Held and TalkClosed (round mt1, part H: the last two)
                        if (kind == KindOpen) ScTalkContext.OnTalkOpen(Sender, id, openFlags);
                        else if (kind == KindHeld) ScTalkContext.OnTalkHeld(Sender, id, openFlags);
                        else if (kind == KindTalkClosed) ScTalkContext.OnTalkClosed(Sender, id, openFlags);   // round TG1: its flags
                    }
                    return;
                }
                if (kind == KindFacts) ScTalkContext.OnFacts(facts);
                else if (kind == KindClose) ScTalkContext.OnFavourClose(id, completed);
                else if (kind == KindMet) ScMet.OnMet(met);                                // round TG1
            }
            catch (Exception e)
            {
                ScLog.Once("net-talkcontext", e);
            }
        }
    }
}
