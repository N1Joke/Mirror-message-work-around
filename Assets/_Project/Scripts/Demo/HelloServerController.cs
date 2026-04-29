using Mirror;
using Project.Networking;
using Zenject;

namespace Project.Demo
{
    public class HelloServerController : IInitializable
    {
        private readonly INetworkMessageBus _bus;

        public HelloServerController(INetworkMessageBus bus)
        {
            _bus = bus;
        }

        public void Initialize()
        {
            _bus.OnClientSubscribed<HelloMessage>(OnClientSubscribedToHello);
        }

        private void OnClientSubscribedToHello(NetworkConnectionToClient conn)
        {
            _bus.SendToClient(conn, new HelloMessage { Text = "Hello Client!" });
        }
    }
}
