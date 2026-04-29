using Mirror;

namespace Project.Networking
{
    public struct ClientSubscribeMessage : NetworkMessage
    {
        public ushort MsgId;
    }
}
