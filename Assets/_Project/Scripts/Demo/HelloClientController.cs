using Project.Networking;
using UnityEngine;
using Zenject;

namespace Project.Demo
{
    public class HelloClientController : IInitializable
    {
        private readonly INetworkMessageBus _bus;

        public HelloClientController(INetworkMessageBus bus)
        {
            _bus = bus;
        }

        public void Initialize()
        {
            _bus.Subscribe<HelloMessage>(OnHelloReceived);
        }

        private void OnHelloReceived(HelloMessage message)
        {
            Debug.Log($"[Client] {message.Text}");
        }
    }
}
