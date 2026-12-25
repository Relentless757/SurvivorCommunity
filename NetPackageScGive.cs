using System;
using System.IO;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round EV3: server to one client - items for that player's bag which are no answer to anything they sent (those come with the
    /// answer: ScActionReply's hint "give"). A random event's present when somebody only begins to talk. The client puts them away as it
    /// does with an answer's (ScItemTx.GiveToLocal): what doesn't fit falls at their feet.
    /// Layout: string items (ScItemTx.StacksToHint). Only to a client that speaks SC's protocol (ScNet.ClientMatches); from protocol 50 on.
    /// </summary>
    public class NetPackageScGive : NetPackage
    {
        private string items = "";

        public override NetPackageDirection PackageDirection { get { return NetPackageDirection.ToClient; } }

        public NetPackageScGive Setup(string _items)
        {
            items = _items ?? "";
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            BinaryReader r = _reader;
            items = r.ReadString();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter w = _writer;
            w.Write(items ?? "");
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            try
            {
                ConnectionManager cm = ScNet.Cm;
                if (cm == null || cm.IsServer) return;           // never lands on the server
                ScItemTx.GiveToLocal(ScCommunity.LocalPlayer, ScItemTx.HintToStacks(items));
            }
            catch (Exception e)
            {
                ScLog.Once("net-give", e);
            }
        }
    }
}
