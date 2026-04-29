using Mirror;
using Zenject;

namespace Project.Networking
{
    public class DiNetworkManager : NetworkManager
    {
        private NetworkMessageBus _bus;

        [Inject]
        public void Construct(INetworkMessageBus bus)
        {
            _bus = (NetworkMessageBus)bus;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            // NetworkServer.Listen() clears handlers before this point.
            _bus.OnServerStarted();
        }

        public override void OnStopServer()
        {
            _bus.OnServerStopped();
            base.OnStopServer();
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            // Keep this before base while conn is still valid.
            _bus.OnServerClientDisconnected(conn);
            base.OnServerDisconnect(conn);
        }

        public override void OnClientConnect()
        {
            // Register handlers before base OnClientConnect calls NetworkClient.Ready().
            _bus.OnClientConnected();
            base.OnClientConnect();
        }

        public override void OnStopClient()
        {
            _bus.OnClientStopped();
            base.OnStopClient();
        }
    }
}
