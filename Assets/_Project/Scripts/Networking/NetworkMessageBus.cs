using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using Zenject;

namespace Project.Networking
{
    // Subscription layer over Mirror messages.
    // Clients register a local handler first, then tell the server which message ids are safe to send.
    public class NetworkMessageBus : INetworkMessageBus, IInitializable, IDisposable
    {
        #region State

        // Server side: message id -> clients that subscribed to this message type.
        private readonly Dictionary<ushort, HashSet<NetworkConnectionToClient>> _serverSubs
            = new Dictionary<ushort, HashSet<NetworkConnectionToClient>>();

        // Client side: message id -> action that registers the Mirror handler again after connect/reconnect.
        private readonly Dictionary<ushort, Action> _clientHandlerRegistrators
            = new Dictionary<ushort, Action>();

        // Keeps the original message Type for public subscription events.
        private readonly Dictionary<ushort, Type> _knownTypes = new Dictionary<ushort, Type>();

        // Server callbacks grouped by message id.
        private readonly Dictionary<ushort, List<Action<NetworkConnectionToClient>>> _typedSubscribed
            = new Dictionary<ushort, List<Action<NetworkConnectionToClient>>>();
        private readonly Dictionary<ushort, List<Action<NetworkConnectionToClient>>> _typedUnsubscribed
            = new Dictionary<ushort, List<Action<NetworkConnectionToClient>>>();

        // Mirror active flags are too broad for this flow: Connecting is not the same as Connected.
        private bool _serverActive;
        private bool _clientConnected;

        public event Action<NetworkConnectionToClient, Type> ClientSubscribed;
        public event Action<NetworkConnectionToClient, Type> ClientUnsubscribed;

        #endregion

        #region Lifecycle

        public void Initialize()
        {
            // Mirror resets static events on shutdown, so handlers are registered from DiNetworkManager lifecycle.
        }

        public void Dispose()
        {
            ClientSubscribed = null;
            ClientUnsubscribed = null;
            _serverSubs.Clear();
            _clientHandlerRegistrators.Clear();
            _knownTypes.Clear();
            _typedSubscribed.Clear();
            _typedUnsubscribed.Clear();
        }

        public void OnServerStarted()
        {
            _serverActive = true;
            _serverSubs.Clear();

            NetworkServer.RegisterHandler<ClientSubscribeMessage>(HandleClientSubscribe, false);
            NetworkServer.RegisterHandler<ClientUnsubscribeMessage>(HandleClientUnsubscribe, false);
        }

        public void OnServerStopped()
        {
            _serverActive = false;
            _serverSubs.Clear();
        }

        public void OnServerClientDisconnected(NetworkConnectionToClient conn)
        {
            foreach (HashSet<NetworkConnectionToClient> set in _serverSubs.Values)
            {
                set.Remove(conn);
            }
        }

        public void OnClientConnected()
        {
            _clientConnected = true;

            // Host mode can route service messages back through the local client.
            NetworkClient.ReplaceHandler<ClientSubscribeMessage>(_ => { }, false);
            NetworkClient.ReplaceHandler<ClientUnsubscribeMessage>(_ => { }, false);

            foreach (KeyValuePair<ushort, Action> kv in _clientHandlerRegistrators)
            {
                kv.Value();
                NetworkClient.Send(new ClientSubscribeMessage { MsgId = kv.Key });
            }
        }

        public void OnClientStopped()
        {
            _clientConnected = false;
        }

        #endregion

        #region Client API

        public void Subscribe<T>(Action<T> handler) where T : struct, NetworkMessage
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            ushort id = NetworkMessageId<T>.Id;
            _knownTypes[id] = typeof(T);

            Action registrator = () => NetworkClient.ReplaceHandler(handler, false);
            _clientHandlerRegistrators[id] = registrator;

            if (_clientConnected)
            {
                registrator();
                NetworkClient.Send(new ClientSubscribeMessage { MsgId = id });
            }
        }

        public void Unsubscribe<T>() where T : struct, NetworkMessage
        {
            ushort id = NetworkMessageId<T>.Id;

            if (!_clientHandlerRegistrators.Remove(id))
            {
                return;
            }

            if (NetworkClient.active)
            {
                NetworkClient.UnregisterHandler<T>();
            }

            if (_clientConnected)
            {
                NetworkClient.Send(new ClientUnsubscribeMessage { MsgId = id });
            }
        }

        #endregion

        #region Server API

        public void OnClientSubscribed<T>(Action<NetworkConnectionToClient> handler)
            where T : struct, NetworkMessage
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            ushort id = NetworkMessageId<T>.Id;
            _knownTypes[id] = typeof(T);

            if (!_typedSubscribed.TryGetValue(id, out List<Action<NetworkConnectionToClient>> list))
            {
                list = new List<Action<NetworkConnectionToClient>>();
                _typedSubscribed[id] = list;
            }
            list.Add(handler);
        }

        public void OnClientUnsubscribed<T>(Action<NetworkConnectionToClient> handler)
            where T : struct, NetworkMessage
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            ushort id = NetworkMessageId<T>.Id;
            _knownTypes[id] = typeof(T);

            if (!_typedUnsubscribed.TryGetValue(id, out List<Action<NetworkConnectionToClient>> list))
            {
                list = new List<Action<NetworkConnectionToClient>>();
                _typedUnsubscribed[id] = list;
            }
            list.Add(handler);
        }

        public void SendToClient<T>(NetworkConnectionToClient conn, T message,
            int channelId = Channels.Reliable) where T : struct, NetworkMessage
        {
            if (conn == null)
            {
                throw new ArgumentNullException(nameof(conn));
            }

            if (!_serverActive)
            {
                Debug.LogWarning($"[NetworkMessageBus] SendToClient<{typeof(T).Name}> ignored: server is not active.");
                return;
            }

            ushort id = NetworkMessageId<T>.Id;
            if (!_serverSubs.TryGetValue(id, out HashSet<NetworkConnectionToClient> set) || !set.Contains(conn))
            {
                Debug.Log($"[NetworkMessageBus] Skip {typeof(T).Name} -> conn {conn.connectionId}: not subscribed.");
                return;
            }

            conn.Send(message, channelId);
        }

        public void SendToAllSubscribed<T>(T message,
            int channelId = Channels.Reliable) where T : struct, NetworkMessage
        {
            if (!_serverActive)
            {
                Debug.LogWarning($"[NetworkMessageBus] SendToAllSubscribed<{typeof(T).Name}> ignored: server is not active.");
                return;
            }

            ushort id = NetworkMessageId<T>.Id;
            if (!_serverSubs.TryGetValue(id, out HashSet<NetworkConnectionToClient> set) || set.Count == 0)
            {
                return;
            }

            foreach (NetworkConnectionToClient conn in set)
            {
                conn.Send(message, channelId);
            }
        }

        #endregion

        #region Service Message Handlers

        private void HandleClientSubscribe(NetworkConnectionToClient conn, ClientSubscribeMessage msg)
        {
            if (!_serverSubs.TryGetValue(msg.MsgId, out HashSet<NetworkConnectionToClient> set))
            {
                set = new HashSet<NetworkConnectionToClient>();
                _serverSubs[msg.MsgId] = set;
            }
            bool isNew = set.Add(conn);

            if (isNew && _typedSubscribed.TryGetValue(msg.MsgId, out List<Action<NetworkConnectionToClient>> typedHandlers))
            {
                foreach (Action<NetworkConnectionToClient> h in typedHandlers.ToArray())
                {
                    h(conn);
                }
            }

            _knownTypes.TryGetValue(msg.MsgId, out Type type);
            if (isNew)
            {
                ClientSubscribed?.Invoke(conn, type);
            }
        }

        private void HandleClientUnsubscribe(NetworkConnectionToClient conn, ClientUnsubscribeMessage msg)
        {
            if (_serverSubs.TryGetValue(msg.MsgId, out HashSet<NetworkConnectionToClient> set))
            {
                set.Remove(conn);
            }

            if (_typedUnsubscribed.TryGetValue(msg.MsgId, out List<Action<NetworkConnectionToClient>> typedHandlers))
            {
                foreach (Action<NetworkConnectionToClient> h in typedHandlers.ToArray())
                {
                    h(conn);
                }
            }

            _knownTypes.TryGetValue(msg.MsgId, out Type type);
            ClientUnsubscribed?.Invoke(conn, type);
        }

        #endregion
    }
}
