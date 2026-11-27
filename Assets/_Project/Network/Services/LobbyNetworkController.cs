using System;
using Cysharp.Threading.Tasks;
using Game.Core.Enums;
using Game.Core.Interfaces;
using Game.Core.Structs;
using Game.Network.Scopes;
using PurrNet;
using TriInspector;
using UnityEngine;
using VContainer;

namespace Game.Network.Services
{
    [DisallowMultipleComponent]
    [DeclareBoxGroup("Estado del Lobby")]
    public sealed class LobbyNetworkController : NetworkBehaviour, ILobbyService
    {
        [Group("Estado del Lobby")]
        [ShowInInspector, ReadOnly]
        private int _legsPlayerId = -1;

        [Group("Estado del Lobby")]
        [ShowInInspector, ReadOnly]
        private bool _legsReady;

        [Group("Estado del Lobby")]
        [ShowInInspector, ReadOnly]
        private int _torsoPlayerId = -1;

        [Group("Estado del Lobby")]
        [ShowInInspector, ReadOnly]
        private bool _torsoReady;

        [Group("Estado del Lobby")]
        [ShowInInspector, ReadOnly]
        private int _selectedRoomIndex;

        public bool AreBothPlayersReady => _legsPlayerId != -1 && _torsoPlayerId != -1 && _legsReady && _torsoReady;
        public int LegsPlayerId => _legsPlayerId;
        public int TorsoPlayerId => _torsoPlayerId;
        public bool LegsReady => _legsReady;
        public bool TorsoReady => _torsoReady;
        public int SelectedRoomIndex => _selectedRoomIndex;

        public event Action<int, PlayerRole, bool> OnPlayerLobbyStateChanged;
        public event Action<bool> OnBothPlayersReadyStatusChanged;
        public event Action<int> OnSelectedRoomChanged;

        private IPlayerRegistry _playerRegistry;
        private ILevelManager _levelManager;
        private INetworkService _networkService;
        private LobbyService _lobbyService;

        [Inject]
        public void Construct(
            IPlayerRegistry playerRegistry = null,
            ILevelManager levelManager = null,
            INetworkService networkService = null,
            ILobbyService lobbyService = null)
        {
            _playerRegistry = playerRegistry;
            _levelManager = levelManager;
            _networkService = networkService;
            if (lobbyService is LobbyService ls)
            {
                _lobbyService = ls;
            }
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();

            if (!isServer)
            {
                Game.Network.Injection.NetworkPrefabInjector.TryInjectFromActiveScope(gameObject);
            }

            ResolveDependenciesIfNeeded();
            _lobbyService?.BindNetworkController(this);

            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null)
            {
                if (isServer)
                {
                    nm.onPlayerJoined -= HandleServerPlayerJoined;
                    nm.onPlayerJoined += HandleServerPlayerJoined;
                    nm.onPlayerLeft -= HandleServerPlayerLeft;
                    nm.onPlayerLeft += HandleServerPlayerLeft;

                    BroadcastLobbyState();
                }
                else
                {
                    RequestSync();
                }
            }
        }

        protected override void OnDespawned()
        {
            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null)
            {
                nm.onPlayerJoined -= HandleServerPlayerJoined;
                nm.onPlayerLeft -= HandleServerPlayerLeft;
            }

            _lobbyService?.UnbindNetworkController(this);

            _legsPlayerId = -1;
            _legsReady = false;
            _torsoPlayerId = -1;
            _torsoReady = false;

            base.OnDespawned();
        }

        protected override void OnDestroy()
        {
            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null)
            {
                nm.onPlayerJoined -= HandleServerPlayerJoined;
                nm.onPlayerLeft -= HandleServerPlayerLeft;
            }

            _lobbyService?.UnbindNetworkController(this);

            base.OnDestroy();
        }

        private void ResolveDependenciesIfNeeded()
        {
            if (_playerRegistry != null && _levelManager != null && _networkService != null && _lobbyService != null) return;

            var container = GameLifetimeScope.Instance != null ? GameLifetimeScope.Instance.Container : null;
            if (container != null)
            {
                try
                {
                    if (_playerRegistry == null) _playerRegistry = container.Resolve<IPlayerRegistry>();
                    if (_levelManager == null) _levelManager = container.Resolve<ILevelManager>();
                    if (_networkService == null) _networkService = container.Resolve<INetworkService>();
                    if (_lobbyService == null)
                    {
                        var svc = container.Resolve<ILobbyService>();
                        if (svc is LobbyService concreteLobby) _lobbyService = concreteLobby;
                    }
                }
                catch { }
            }
        }

        private void HandleServerPlayerJoined(PlayerID player, bool isReconnect, bool asServer)
        {
            if (!asServer || !isServer) return;
            BroadcastLobbyState();
        }

        private void HandleServerPlayerLeft(PlayerID player, bool asServer)
        {
            if (!asServer || !isServer) return;

            int leftPlayerId = (int)player.id.value;
            bool changed = false;

            if (_legsPlayerId == leftPlayerId)
            {
                _legsPlayerId = -1;
                _legsReady = false;
                changed = true;
            }

            if (_torsoPlayerId == leftPlayerId)
            {
                _torsoPlayerId = -1;
                _torsoReady = false;
                changed = true;
            }

            if (changed)
            {
                BroadcastLobbyState();
            }
        }

        #region ILobbyService Public API

        public void RequestSync()
        {
            if (isServer)
            {
                BroadcastLobbyState();
            }
            else if (isSpawned)
            {
                RequestSyncServerRpc();
            }
        }

        public void SelectRole(PlayerRole role)
        {
            ResolveDependenciesIfNeeded();
            int localId = GetLocalPlayerId();
            RequestRoleSelectionServerRpc(role, localId);
        }

        public void ToggleReady()
        {
            ResolveDependenciesIfNeeded();
            int localId = GetLocalPlayerId();
            RequestToggleReadyServerRpc(localId);
        }

        public void StartGame()
        {
            RequestStartGameServerRpc();
        }

        private int GetLocalPlayerId()
        {
            if (_networkService != null && _networkService.LocalPlayerId >= 0)
            {
                return _networkService.LocalPlayerId;
            }

            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null)
            {
                if (nm.isLocalPlayerReady)
                {
                    return (int)nm.localPlayer.id.value;
                }
                if (nm.isServer)
                {
                    return 0;
                }
                if (nm.isClient)
                {
                    return 1;
                }
            }

            return -1;
        }

        #endregion

        #region ServerRpc

        [ServerRpc(requireOwnership: false)]
        public void RequestSyncServerRpc()
        {
            if (!isServer) return;
            BroadcastLobbyState();
        }

        [ServerRpc(requireOwnership: false)]
        public void RequestRoleSelectionServerRpc(PlayerRole requestedRole, int clientReportedId = -1, RPCInfo info = default)
        {
            if (!isServer) return;

            int playerId = ResolveSenderPlayerId(info, clientReportedId);
            if (playerId < 0) return;

            ApplyRoleSelection(playerId, requestedRole);
            BroadcastLobbyState();
        }

        private void ApplyRoleSelection(int playerId, PlayerRole requestedRole)
        {
            if (requestedRole == PlayerRole.Legs)
            {
                if (_legsPlayerId != -1 && _legsPlayerId != playerId && _legsReady)
                {
                    return;
                }

                if (_legsPlayerId != -1 && _legsPlayerId != playerId)
                {
                    _torsoPlayerId = _legsPlayerId;
                    _torsoReady = false;
                }

                if (_torsoPlayerId == playerId)
                {
                    _torsoPlayerId = -1;
                    _torsoReady = false;
                }

                _legsPlayerId = playerId;
                _legsReady = false;
            }
            else if (requestedRole == PlayerRole.Torso)
            {
                if (_torsoPlayerId != -1 && _torsoPlayerId != playerId && _torsoReady)
                {
                    return;
                }

                if (_torsoPlayerId != -1 && _torsoPlayerId != playerId)
                {
                    _legsPlayerId = _torsoPlayerId;
                    _legsReady = false;
                }

                if (_legsPlayerId == playerId)
                {
                    _legsPlayerId = -1;
                    _legsReady = false;
                }

                _torsoPlayerId = playerId;
                _torsoReady = false;
            }
        }

        [ServerRpc(requireOwnership: false)]
        public void RequestToggleReadyServerRpc(int clientReportedId = -1, RPCInfo info = default)
        {
            if (!isServer) return;

            int playerId = ResolveSenderPlayerId(info, clientReportedId);
            if (playerId < 0) return;

            if (_legsPlayerId == playerId)
            {
                _legsReady = !_legsReady;
            }
            else if (_torsoPlayerId == playerId)
            {
                _torsoReady = !_torsoReady;
            }

            BroadcastLobbyState();
        }

        private int ResolveSenderPlayerId(RPCInfo info, int clientReportedId)
        {
            if (info.sender.id.value > 0)
            {
                return (int)info.sender.id.value;
            }

            if (clientReportedId > 0)
            {
                return clientReportedId;
            }

            // If caller explicitly reported 0, it was initiated locally by Host
            if (clientReportedId == 0)
            {
                return 0;
            }

            // Fallback for remote client if clientReportedId was unresolved/negative
            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null && nm.isServer)
            {
                var players = nm.players;
                for (int i = 0; i < players.Count; i++)
                {
                    if (!players[i].isServer && players[i].id.value > 0)
                    {
                        return (int)players[i].id.value;
                    }
                }
            }

            if (isServer)
            {
                return 0;
            }

            int localId = GetLocalPlayerId();
            if (localId >= 0)
            {
                return localId;
            }

            return -1;
        }

        public void SetSelectedRoom(int roomIndex)
        {
            RequestSetSelectedRoomServerRpc(roomIndex);
        }

        [ServerRpc(requireOwnership: false)]
        public void RequestSetSelectedRoomServerRpc(int roomIndex)
        {
            if (!isServer) return;
            _selectedRoomIndex = roomIndex;
            BroadcastLobbyState();
        }

        [ServerRpc(requireOwnership: false)]
        public void RequestStartGameServerRpc()
        {
            if (!isServer || !AreBothPlayersReady) return;

            ResolveDependenciesIfNeeded();

            if (_levelManager != null)
            {
                _levelManager.LoadRoomAsync(_selectedRoomIndex).Forget();
            }
            else
            {
                Debug.LogWarning("[LobbyNetworkController] LevelManager not found when starting game.");
            }
        }

        private void BroadcastLobbyState()
        {
            var packet = new LobbyStatePacket(_legsPlayerId, _legsReady, _torsoPlayerId, _torsoReady, _selectedRoomIndex);
            SyncLobbyStateObserversRpc(packet);
        }

        #endregion

        #region ObserversRpc

        [ObserversRpc(runLocally: true, bufferLast: true)]
        private void SyncLobbyStateObserversRpc(LobbyStatePacket state)
        {
            int legsId = state.LegsPlayerId;
            bool legsReady = state.LegsReady;
            int torsoId = state.TorsoPlayerId;
            bool torsoReady = state.TorsoReady;
            int selectedRoomIndex = state.SelectedRoomIndex;

            _legsPlayerId = legsId;
            _legsReady = legsReady;
            _torsoPlayerId = torsoId;
            _torsoReady = torsoReady;
            _selectedRoomIndex = selectedRoomIndex;

            ResolveDependenciesIfNeeded();

            if (_playerRegistry != null)
            {
                if (legsId != -1)
                {
                    _playerRegistry.TryAssignRole(legsId, PlayerRole.Legs);
                    _playerRegistry.TrySetPlayerReady(legsId, legsReady);
                }

                if (torsoId != -1)
                {
                    _playerRegistry.TryAssignRole(torsoId, PlayerRole.Torso);
                    _playerRegistry.TrySetPlayerReady(torsoId, torsoReady);
                }
            }

            OnPlayerLobbyStateChanged?.Invoke(legsId, PlayerRole.Legs, legsReady);
            OnPlayerLobbyStateChanged?.Invoke(torsoId, PlayerRole.Torso, torsoReady);
            OnBothPlayersReadyStatusChanged?.Invoke(AreBothPlayersReady);
            OnSelectedRoomChanged?.Invoke(selectedRoomIndex);

            _lobbyService?.UpdateLobbyState(legsId, legsReady, torsoId, torsoReady, selectedRoomIndex);
        }

        #endregion
    }
}
