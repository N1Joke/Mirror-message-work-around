using System;
using Mirror;

namespace Project.Networking
{
    public interface INetworkMessageBus
    {
        void Subscribe<T>(Action<T> handler) where T : struct, NetworkMessage;

        void Unsubscribe<T>() where T : struct, NetworkMessage;

        void SendToClient<T>(NetworkConnectionToClient conn, T message,
            int channelId = Channels.Reliable) where T : struct, NetworkMessage;

        void SendToAllSubscribed<T>(T message,
            int channelId = Channels.Reliable) where T : struct, NetworkMessage;

        void OnClientSubscribed<T>(Action<NetworkConnectionToClient> handler)
            where T : struct, NetworkMessage;

        void OnClientUnsubscribed<T>(Action<NetworkConnectionToClient> handler)
            where T : struct, NetworkMessage;

        event Action<NetworkConnectionToClient, Type> ClientSubscribed;
        event Action<NetworkConnectionToClient, Type> ClientUnsubscribed;
    }
}
