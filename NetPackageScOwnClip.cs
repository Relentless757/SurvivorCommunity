using System;
using System.IO;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LT1 (protocol 19): server to the clients near one of its bodies - a clip of SC's own (ScOwnClips: the latrine
    /// cleaner's mopping and wiping) started on it, or, with an empty name, ended early. Sent only to clients that said hello with
    /// SC's protocol and whose player is within ScOwnClips.RelayMeters. Each client plays its own copy of the clip from its own
    /// Resources/SCDailyLife.unity3d (ScOwnClips.FromServer).
    /// Layout: entityId (int32); the clip's name (string; empty: stop); its seconds (single); stowed (bool): her held item was
    /// stowed for it on the server.
    /// </summary>
    public class NetPackageScOwnClip : NetPackage
    {
        private int entityId;
        private string name = "";
        private float seconds;
        private bool stowed;

        public override NetPackageDirection PackageDirection { get { return NetPackageDirection.ToClient; } }

        public NetPackageScOwnClip Setup(int _entityId, string _name, float _seconds, bool _stowed)
        {
            entityId = _entityId;
            name = _name ?? "";
            seconds = _seconds;
            stowed = _stowed;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            BinaryReader r = _reader;
            entityId = r.ReadInt32();
            name = r.ReadString();
            seconds = r.ReadSingle();
            stowed = r.ReadBoolean();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter w = _writer;
            w.Write(entityId);
            w.Write(name ?? "");
            w.Write(seconds);
            w.Write(stowed);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                if (cm == null || cm.IsServer) return;     // the server's own bodies play their clips themselves
                ScOwnClips.FromServer(entityId, name, seconds, stowed);
            }
            catch (Exception e)
            {
                ScLog.Once("net-own-clip", e);
            }
        }
    }
}
