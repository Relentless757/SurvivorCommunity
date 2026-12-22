using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MIL5 (protocol 41): server to the clients near a place - a sound of SC's own there now (ScWorldSound: the drone
    /// strike's missile). Sent only to clients that said hello with SC's protocol and whose player is within
    /// ScWorldSound.RelayMeters. Each client plays its own copy of Resources/Sounds/&lt;name&gt;.ogg, and only a name it knows.
    /// Round MIL5a (protocol 42): two of the names are the drone blast's look (ScDroneBlast), and the scale of that look is in every
    /// message - the server's MilitaryDroneBlastScale, or what an admin's sc mil drone show gave.
    /// Layout: the name (a byte: its length, at most 255, then that many ASCII bytes); the place x, y, z in the world (single
    /// each); the scale (single).
    /// </summary>
    public class NetPackageScSound : NetPackage
    {
        /// <summary>The name's most bytes on the wire (its length is one byte).</summary>
        public const int MaxNameBytes = 255;

        private string name = "";
        private Vector3 at;
        private float scale;

        public override NetPackageDirection PackageDirection { get { return NetPackageDirection.ToClient; } }

        public NetPackageScSound Setup(string _name, Vector3 _at, float _scale)
        {
            name = _name ?? "";
            at = _at;
            scale = _scale;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            BinaryReader r = _reader;
            int len = r.ReadByte();
            name = len > 0 ? Encoding.ASCII.GetString(r.ReadBytes(len)) : "";
            at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            scale = r.ReadSingle();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter w = _writer;
            byte[] bytes = Encoding.ASCII.GetBytes(name ?? "");
            int len = Math.Min(bytes.Length, MaxNameBytes);
            w.Write((byte)len);
            w.Write(bytes, 0, len);
            w.Write(at.x);
            w.Write(at.y);
            w.Write(at.z);
            w.Write(scale);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                if (cm == null || cm.IsServer) return;     // the server plays its own (ScWorldSound.At)
                ScWorldSound.Here(name, at, scale);
            }
            catch (Exception e)
            {
                ScLog.Once("net-sound", e);
            }
        }
    }
}
