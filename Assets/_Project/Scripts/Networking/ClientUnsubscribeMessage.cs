using Mirror;

namespace Project.Networking
{
    public struct ClientUnsubscribeMessage : NetworkMessage
    {
        public ushort MsgId;
    }
}
