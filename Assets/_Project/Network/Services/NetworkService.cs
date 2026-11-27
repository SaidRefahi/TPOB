using System;
using System.Net;
using Cysharp.Threading.Tasks;
using Game.Core.Events;
using Game.Core.Interfaces;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace Game.Network.Services
{
    public sealed class NetworkService : INetworkService, IDisposable
    {
        public const string DefaultMasterServerUrl = "https://purrtransport.purrservers.com/";
        public const string DefaultRoomCode = "TPOB-ROOM";
        public const ushort DefaultUdpPort = 5000;

        private readonly IGameEventBus _eventBus;
        private NetworkManager _cachedManager;
        private bool _connectViaDirectUdp;

        private NetworkManager Manager
        {
            get
            {
                if (_cachedManager == null && NetworkManager.main != null)
                {
                    BindManager(NetworkManager.main);
                }
                return _cachedManager;
            }
        }

        public bool IsServer => Manager != null && _cachedManager.isServer;
        public bool IsClient => Manager != null && _cachedManager.isClient;
        public bool IsConnected => Manager != null &&
            (_cachedManager.serverState == ConnectionState.Connected || _cachedManager.clientState == ConnectionState.Connected);

        public int LocalPlayerId => Manager != null && _cachedManager.isLocalPlayerReady
            ? (int)_cachedManager.localPlayer.id.value
            : -1;

        public string ConnectionRouteSummary => ResolveConnectionRouteSummary();
        public int CurrentPingMs => ResolveCurrentPingMs();

        public event Action OnConnected;
        public event Action OnDisconnected;
        public event Action<int, bool> OnPlayerConnected;
        public event Action<int> OnPlayerDisconnected;

        private readonly GameObject _lobbyPrefab;
        private readonly Game.Network.Injection.INetworkPrefabInjector _prefabInjector;

        public NetworkService(
            IGameEventBus eventBus,
            GameObject lobbyPrefab = null,
            Game.Network.Injection.INetworkPrefabInjector prefabInjector = null)
        {
            _eventBus = eventBus;
            _lobbyPrefab = lobbyPrefab;
            _prefabInjector = prefabInjector;
            InitializeManager();
        }

        private void InitializeManager()
        {
            if (NetworkManager.main != null)
            {
                BindManager(NetworkManager.main);
            }
        }

        public void BindManager(NetworkManager manager)
        {
            if (_cachedManager != null)
            {
                UnbindManager();
            }

            _cachedManager = manager;
            if (_cachedManager == null) return;

            _cachedManager.onServerConnectionState += HandleServerConnectionState;
            _cachedManager.onClientConnectionState += HandleClientConnectionState;
            _cachedManager.onPlayerJoined += HandlePlayerJoined;
            _cachedManager.onPlayerLeft += HandlePlayerLeft;

            if (_cachedManager.serverState == ConnectionState.Connected || _cachedManager.clientState == ConnectionState.Connected)
            {
                Debug.Log("[NetworkService] Manager bound while already connected; notifying OnConnected.");
                OnConnected?.Invoke();
            }
        }

        private void UnbindManager()
        {
            if (_cachedManager == null) return;

            _cachedManager.onServerConnectionState -= HandleServerConnectionState;
            _cachedManager.onClientConnectionState -= HandleClientConnectionState;
            _cachedManager.onPlayerJoined -= HandlePlayerJoined;
            _cachedManager.onPlayerLeft -= HandlePlayerLeft;
            _cachedManager = null;
        }

        private string _fallbackRoomName = DefaultRoomCode;

        public string RoomName
        {
            get
            {
                var purr = GetPurrTransport(createIfMissing: false);
                return purr != null && !string.IsNullOrEmpty(purr.roomName) ? purr.roomName : _fallbackRoomName;
            }
            set
            {
                _fallbackRoomName = value;
                var purr = GetPurrTransport(createIfMissing: true);
                if (purr != null)
                {
                    purr.roomName = value;
                }
            }
        }

        public string ServerAddress
        {
            get
            {
                var udp = GetUDPTransport(createIfMissing: false);
                return udp != null ? udp.address : "127.0.0.1";
            }
            set
            {
                var udp = GetUDPTransport(createIfMissing: true);
                if (udp != null)
                {
                    udp.address = value;
                }
            }
        }

        public ushort ServerPort
        {
            get
            {
                var udp = GetUDPTransport(createIfMissing: false);
                return udp != null ? udp.serverPort : DefaultUdpPort;
            }
            set
            {
                var udp = GetUDPTransport(createIfMissing: true);
                if (udp != null)
                {
                    udp.serverPort = value;
                }
            }
        }

        public static bool TryParseDirectEndpoint(string target, ushort fallbackPort, out string address, out ushort port)
        {
            address = string.Empty;
            port = fallbackPort;

            if (string.IsNullOrWhiteSpace(target))
            {
                return false;
            }

            string trimmed = target.Trim();
            int colonIdx = trimmed.LastIndexOf(':');
            string hostCandidate = trimmed;

            if (colonIdx > 0 && trimmed.IndexOf(':') == colonIdx)
            {
                string portPart = trimmed.Substring(colonIdx + 1);
                if (ushort.TryParse(portPart, out ushort parsedPort))
                {
                    hostCandidate = trimmed.Substring(0, colonIdx);
                    port = parsedPort;
                }
            }

            if (string.Equals(hostCandidate, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                address = "127.0.0.1";
                return true;
            }

            // Require dotted-quad for IPv4 so numeric room codes (e.g. "4821") are never parsed as integer IPs
            int dotCount = 0;
            for (int i = 0; i < hostCandidate.Length; i++)
            {
                if (hostCandidate[i] == '.') dotCount++;
            }

            if (dotCount == 3 && IPAddress.TryParse(hostCandidate, out IPAddress ipv4) && ipv4.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                address = ipv4.ToString();
                return true;
            }

            if (hostCandidate.IndexOf(':') >= 0 && IPAddress.TryParse(hostCandidate, out IPAddress ipv6) && ipv6.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                address = ipv6.ToString();
                return true;
            }

            return false;
        }

        private CompositeTransport GetCompositeTransport()
        {
            EnsureManager();
            if (_cachedManager == null) return null;
            if (_cachedManager.transport is CompositeTransport composite) return composite;
            return _cachedManager.GetComponent<CompositeTransport>();
        }

        private PurrTransport GetPurrTransport(bool createIfMissing = true)
        {
            EnsureManager();
            if (_cachedManager == null) return null;
            if (_cachedManager.transport is PurrTransport purr) return purr;
            var comp = _cachedManager.GetComponent<PurrTransport>();
            if (comp == null && createIfMissing)
            {
                comp = _cachedManager.gameObject.AddComponent<PurrTransport>();
            }
            return comp;
        }

        private UDPTransport GetUDPTransport(bool createIfMissing = true)
        {
            EnsureManager();
            if (_cachedManager == null) return null;
            if (_cachedManager.transport is UDPTransport udp) return udp;
            var comp = _cachedManager.GetComponent<UDPTransport>();
            if (comp == null && createIfMissing)
            {
                comp = _cachedManager.gameObject.AddComponent<UDPTransport>();
                comp.serverPort = DefaultUdpPort;
                comp.address = "127.0.0.1";
            }
            return comp;
        }

        public GenericTransport ConfigureHostTransports()
        {
            Application.runInBackground = true;

            var purr = GetPurrTransport(createIfMissing: true);
            if (purr != null)
            {
                if (string.IsNullOrWhiteSpace(purr.roomName))
                {
                    purr.roomName = !string.IsNullOrWhiteSpace(_fallbackRoomName) ? _fallbackRoomName : DefaultRoomCode;
                }
                purr.attemptDirectConnection = true;
                purr.masterServer = DefaultMasterServerUrl;
                purr.SetServer(default);
            }

            var udp = GetUDPTransport(createIfMissing: false);
            if (udp != null && udp.serverPort == 0)
            {
                udp.serverPort = DefaultUdpPort;
            }

            var composite = GetCompositeTransport();
            if (composite != null)
            {
                composite.ClearServerTransportFilter();
                composite.SetClientTransport<LocalTransport>();
                return composite.clientTransport;
            }

            return _cachedManager != null ? _cachedManager.transport : null;
        }

        public GenericTransport ConfigureClientTransports()
        {
            Application.runInBackground = true;

            var composite = GetCompositeTransport();
            if (_connectViaDirectUdp)
            {
                var udp = GetUDPTransport(createIfMissing: true);
                if (composite != null && udp != null)
                {
                    composite.SetClientTransport<UDPTransport>();
                    return composite.clientTransport;
                }
                return udp;
            }

            var purr = GetPurrTransport(createIfMissing: true);
            if (purr != null)
            {
                if (string.IsNullOrWhiteSpace(purr.roomName))
                {
                    purr.roomName = !string.IsNullOrWhiteSpace(_fallbackRoomName) ? _fallbackRoomName : DefaultRoomCode;
                }
                purr.attemptDirectConnection = true;
                purr.masterServer = DefaultMasterServerUrl;
            }

            if (composite != null)
            {
                composite.SetClientTransport<PurrTransport>();
                return composite.clientTransport;
            }

            return purr;
        }

        public void StartHost()
        {
            EnsureManager();
            if (_cachedManager == null)
            {
                Debug.LogError("[NetworkService] Cannot StartHost: NetworkManager not found!");
                return;
            }

            if (_cachedManager.serverState == ConnectionState.Disconnecting ||
                _cachedManager.clientState == ConnectionState.Disconnecting)
            {
                WaitAndStartHostAsync().Forget();
                return;
            }

            ExecuteStartHost();
        }

        private async UniTaskVoid WaitAndStartHostAsync()
        {
            while (_cachedManager != null &&
                   (_cachedManager.serverState == ConnectionState.Disconnecting ||
                    _cachedManager.clientState == ConnectionState.Disconnecting))
            {
                await UniTask.Yield();
            }

            if (_cachedManager != null)
            {
                ExecuteStartHost();
            }
        }

        private void ExecuteStartHost()
        {
            _connectViaDirectUdp = false;
            ConfigureHostTransports();

            _cachedManager.StartServer();
            _cachedManager.StartClient();

            if (_cachedManager.serverState == ConnectionState.Connected || _cachedManager.clientState == ConnectionState.Connected)
            {
                EnsureLobbyControllerSpawned();
                OnConnected?.Invoke();
            }
        }

        public void StartHost(ushort port)
        {
            ServerPort = port;
            StartHost();
        }

        public void StartHostWithRoom(string roomName)
        {
            RoomName = roomName;
            StartHost();
        }

        public void StartClient()
        {
            EnsureManager();
            if (_cachedManager == null)
            {
                Debug.LogError("[NetworkService] Cannot StartClient: NetworkManager not found!");
                return;
            }

            if (_cachedManager.clientState == ConnectionState.Disconnecting)
            {
                WaitAndStartClientAsync().Forget();
                return;
            }

            ExecuteStartClient();
        }

        private async UniTaskVoid WaitAndStartClientAsync()
        {
            while (_cachedManager != null && _cachedManager.clientState == ConnectionState.Disconnecting)
            {
                await UniTask.Yield();
            }

            if (_cachedManager != null)
            {
                ExecuteStartClient();
            }
        }

        private void ExecuteStartClient()
        {
            ConfigureClientTransports();
            _cachedManager.StartClient();

            if (_cachedManager.clientState == ConnectionState.Connected)
            {
                OnConnected?.Invoke();
            }
        }

        public void StartClient(string address, ushort port)
        {
            if (TryParseDirectEndpoint(address, port, out string parsedIp, out ushort parsedPort))
            {
                _connectViaDirectUdp = true;
                ServerAddress = parsedIp;
                ServerPort = parsedPort;
            }
            else
            {
                _connectViaDirectUdp = false;
                RoomName = address;
            }

            StartClient();
        }

        public void StartClientWithRoom(string roomNameOrAddress)
        {
            if (TryParseDirectEndpoint(roomNameOrAddress, ServerPort, out string parsedIp, out ushort parsedPort))
            {
                _connectViaDirectUdp = true;
                ServerAddress = parsedIp;
                ServerPort = parsedPort;
            }
            else
            {
                _connectViaDirectUdp = false;
                RoomName = roomNameOrAddress;
            }

            StartClient();
        }

        private string ResolveConnectionRouteSummary()
        {
            if (!IsConnected || _cachedManager == null)
            {
                return "Offline";
            }

            var purr = GetPurrTransport(createIfMissing: false);
            var composite = GetCompositeTransport();

            if (IsServer)
            {
                if (purr != null && purr.p2pConnectionCount > 0)
                {
                    return "Host RAM + P2P UDP";
                }
                if (purr != null && purr.listenerState == ConnectionState.Connected)
                {
                    return string.IsNullOrEmpty(purr.region) ? "Host RAM + Relay" : $"Host RAM + Relay ({purr.region})";
                }
                return "Host (Local RAM)";
            }

            if (composite != null && composite.clientTransport is UDPTransport)
            {
                return "LAN Directa (UDP)";
            }

            if (purr != null)
            {
                switch (purr.clientSessionLink)
                {
                    case PurrTransport.SessionLink.P2P:
                        return "Online P2P Directo";
                    case PurrTransport.SessionLink.Relay:
                        return string.IsNullOrEmpty(purr.region) ? "Online Vía Relay" : $"Online Relay ({purr.region})";
                    case PurrTransport.SessionLink.Resolving:
                        return "Negociando P2P...";
                }
            }

            return "Conectado";
        }

        private int ResolveCurrentPingMs()
        {
            if (!IsConnected || _cachedManager == null)
            {
                return 0;
            }

            var purr = GetPurrTransport(createIfMissing: false);
            if (IsServer)
            {
                if (purr != null && purr.hostRelayRoundTripTime >= 0)
                {
                    return purr.hostRelayRoundTripTime;
                }
                return 0;
            }

            var composite = GetCompositeTransport();
            if (composite != null && composite.clientTransport is LocalTransport)
            {
                return 0;
            }

            if (purr != null)
            {
                int rtt = purr.GetRoundTripTime(default, false);
                if (rtt >= 0) return rtt;
                if (purr.clientRelayRoundTripTime >= 0) return purr.clientRelayRoundTripTime;
            }

            return 0;
        }

        private bool _isDisconnecting;

        public void Disconnect()
        {
            EnsureManager();
            if (_cachedManager == null) return;
            if (_isDisconnecting) return;
            _isDisconnecting = true;

            try
            {
                if (_cachedManager.serverState != ConnectionState.Disconnected)
                {
                    _cachedManager.StopServer();
                }

                if (_cachedManager.clientState != ConnectionState.Disconnected)
                {
                    _cachedManager.StopClient();
                }
            }
            finally
            {
                _isDisconnecting = false;
            }
        }

        private void EnsureManager()
        {
            if (_cachedManager == null)
            {
                var nm = NetworkManager.main != null ? NetworkManager.main : UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
                if (nm != null)
                {
                    BindManager(nm);
                }
            }
        }

        private void HandleServerConnectionState(ConnectionState state)
        {
            Debug.Log($"[NetworkService] Server Connection State: {state}");
            if (state == ConnectionState.Connected)
            {
                EnsureLobbyControllerSpawned();
                OnConnected?.Invoke();
            }
            else if (state == ConnectionState.Disconnected)
            {
                if (_cachedManager == null || !_cachedManager.isClient || _cachedManager.clientState == ConnectionState.Disconnected)
                {
                    OnDisconnected?.Invoke();
                }
            }
        }

        private void EnsureLobbyControllerSpawned()
        {
            if (_cachedManager == null || !_cachedManager.isServer) return;

            var existing = UnityEngine.Object.FindFirstObjectByType<LobbyNetworkController>();
            if (existing != null && existing.isSpawned)
            {
                return;
            }

            GameObject prefabToSpawn = _lobbyPrefab;
            if (prefabToSpawn != null)
            {
                var instance = _prefabInjector != null
                    ? _prefabInjector.InstantiateAndInject(prefabToSpawn, Vector3.zero, Quaternion.identity)
                    : UnityEngine.Object.Instantiate(prefabToSpawn);
                _cachedManager.Spawn(instance);
            }
            else
            {
                Debug.LogWarning("[NetworkService] Cannot spawn LobbyNetworkController: No lobbyPrefab provided to NetworkService.");
            }
        }

        private void HandleClientConnectionState(ConnectionState state)
        {
            Debug.Log($"[NetworkService] Client Connection State: {state}");
            if (state == ConnectionState.Connected)
            {
                OnConnected?.Invoke();
            }
            else if (state == ConnectionState.Disconnected)
            {
                if (_cachedManager == null || !_cachedManager.isServer || _cachedManager.serverState == ConnectionState.Disconnected)
                {
                    OnDisconnected?.Invoke();
                }
            }
        }

        private void HandlePlayerJoined(PlayerID player, bool isReconnect, bool asServer)
        {
            if (_cachedManager != null && _cachedManager.isServer && !asServer)
            {
                return;
            }

            int playerId = (int)player.id.value;
            bool isLocal = _cachedManager != null && _cachedManager.localPlayer == player;

            OnPlayerConnected?.Invoke(playerId, isLocal);
            _eventBus?.Publish(new PlayerConnectedEvent(playerId, isLocal));
        }

        private void HandlePlayerLeft(PlayerID player, bool asServer)
        {
            int playerId = (int)player.id.value;

            OnPlayerDisconnected?.Invoke(playerId);
            _eventBus?.Publish(new PlayerDisconnectedEvent(playerId));
        }

        public void Dispose()
        {
            UnbindManager();
        }
    }
}
