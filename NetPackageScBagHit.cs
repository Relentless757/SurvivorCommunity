using System;
using System.IO;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PB1 part 2 (protocol 18): a punching bag was hit - its sway (ScBagSway). Both ways: a client that hit a bag tells the
    /// server (only once the server's hello said it runs SC's protocol, and only when the server knows this package); the server
    /// shows it (unless it is dedicated) and sends it to every other client with SC's protocol whose player is within
    /// ScBagSway.RelayMeters, a trainee's swings and the host's own hits included. A client's word is checked on the server (a bag
    /// there, the client near it, a sane kick) before it goes on.
    /// Layout: the bag's parent cell x, y, z (int32 each), the push's direction in world X and Z (single each), the kick in degrees (single).
    /// </summary>
    public class NetPackageScBagHit : NetPackage
    {
        private Vector3i pos;
        private float dx, dz, kick;

        public NetPackageScBagHit Setup(Vector3i _pos, Vector2 _dir, float _kick)
        {
            pos = _pos;
            dx = _dir.x;
            dz = _dir.y;
            kick = _kick;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            BinaryReader r = _reader;
            pos = new Vector3i(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            dx = r.ReadSingle();
            dz = r.ReadSingle();
            kick = r.ReadSingle();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter w = _writer;
            w.Write(pos.x);
            w.Write(pos.y);
            w.Write(pos.z);
            w.Write(dx);
            w.Write(dz);
            w.Write(kick);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                if (cm == null) return;
                if (cm.IsServer) ScBagSway.FromClient(Sender, pos, new Vector2(dx, dz), kick);
                else ScBagSway.FromServer(pos, new Vector2(dx, dz), kick);
            }
            catch (Exception e)
            {
                ScLog.Once("net-bag-hit", e);
            }
        }
    }
}
