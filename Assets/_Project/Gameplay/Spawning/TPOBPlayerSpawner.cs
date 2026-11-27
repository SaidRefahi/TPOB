using System.Collections.Generic;
using Game.Core.Enums;
using Game.Core.Interfaces;
using Game.Gameplay.Player.Legs;
using Game.Gameplay.Player.Torso;
using Game.Network.Scopes;
using PurrNet;
using PurrNet.Modules;
using TriInspector;
using UnityEngine;
using VContainer;

namespace Game.Gameplay.Spawning
{
    [DisallowMultipleComponent]
    [DeclareBoxGroup("Prefabs")]
    [DeclareBoxGroup("Configuración")]
    public sealed class TPOBPlayerSpawner : NetworkBehaviour
    {
        [Group("Prefabs")]
        [SerializeField] private GameObject _legsPrefab;

        [Group("Prefabs")]
        [SerializeField] private GameObject _torsoPrefab;

        [Group("Configuración")]
        [SerializeField] private SpawnPointManager _spawnPointManager;

        [Group("Configuración")]
        [SerializeField] private bool _autoSpawnOnStart = true;

        [Group("Configuración")]
        [SerializeField] private bool _spawnLegsInEditor = true;

        [Group("Configuración")]
        [SerializeField] private bool _spawnTorsoInEditor = true;

        private IPlayerRegistry _playerRegistry;
        private IGameManager _gameManager;
        private Game.Network.Injection.INetworkPrefabInjector _prefabInjector;
        private readonly HashSet<int> _spawnedPlayers = new(4);
        private SceneID _cachedSceneId;

        [Inject]
        public void Construct(
            IPlayerRegistry playerRegistry = null, 
            IGameManager gameManager = null,
            Game.Network.Injection.INetworkPrefabInjector prefabInjector = null)
        {
            _playerRegistry = playerRegistry;
            _gameManager = gameManager;
            _prefabInjector = prefabInjector;
        }

        private void Awake()
        {
            if (_spawnPointManager == null)
            {
                _spawnPointManager = FindFirstObjectByType<SpawnPointManager>();
            }
        }

        private void Start()
        {
            if (!_autoSpawnOnStart)
            {
                return;
            }

            var nm = networkManager != null ? networkManager : NetworkManager.main;
            bool isOfflineOrLocal = (_gameManager != null && _gameManager.IsLocalMode) ||
                                    nm == null ||
                                    nm.isOffline ||
                                    (!nm.isServer && !nm.isClient);

            // In local/offline mode, instantiate both players and immediately register them to the RobotCoordinator
            if (isOfflineOrLocal)
            {
                GameObject legsObj = null;
                GameObject torsoObj = null;

                if (_spawnLegsInEditor && Object.FindFirstObjectByType<LegsController>() == null)
                {
                    legsObj = SpawnPlayerForRole(-1, PlayerRole.Legs);
                }

                if (_spawnTorsoInEditor && Object.FindFirstObjectByType<TorsoController>() == null)
                {
                    torsoObj = SpawnPlayerForRole(-2, PlayerRole.Torso);
                }

                var coordinator = Object.FindFirstObjectByType<Player.Robot.RobotCoordinator>();
                if (coordinator != null)
                {
                    if (legsObj != null && legsObj.TryGetComponent<LegsController>(out var legs))
                    {
                        coordinator.RegisterLegs(legs);
                    }
                    if (torsoObj != null && torsoObj.TryGetComponent<TorsoController>(out var torso))
                    {
                        coordinator.RegisterTorso(torso);
                    }
                }
            }
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            _spawnedPlayers.Clear();

            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null)
            {
                nm.onLocalPlayerReceivedID -= HandleLocalPlayerReceivedId;
                nm.onLocalPlayerReceivedID += HandleLocalPlayerReceivedId;

                if (isServer)
                {
                    nm.onPlayerJoined -= HandleServerPlayerJoined;
                    nm.onPlayerJoined += HandleServerPlayerJoined;
                    nm.onPlayerLeft -= HandleServerPlayerLeft;
                    nm.onPlayerLeft += HandleServerPlayerLeft;
                }
            }

            if (!isServer)
            {
                return;
            }

            ResolvePlayerRegistry();

            if (_playerRegistry != null)
            {
                _playerRegistry.OnRoleAssigned -= HandleRoleAssigned;
                _playerRegistry.OnRoleAssigned += HandleRoleAssigned;
            }

            if (nm != null && nm.TryGetModule<ScenesModule>(true, out var scenes) &&
                nm.TryGetModule<ScenePlayersModule>(true, out var scenePlayersModule))
            {
                if (scenes.TryGetSceneID(gameObject.scene, out var sceneId))
                {
                    _cachedSceneId = sceneId;
                    scenePlayersModule.onPlayerLoadedScene -= HandlePlayerLoadedScene;
                    scenePlayersModule.onPlayerLoadedScene += HandlePlayerLoadedScene;

                    if (scenePlayersModule.TryGetPlayersInScene(sceneId, out var playersInScene))
                    {
                        foreach (var player in playersInScene)
                        {
                            HandlePlayerLoadedScene(player, sceneId, true);
                        }
                    }
                }
            }
        }

        protected override void OnDestroy()
        {
            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null)
            {
                nm.onLocalPlayerReceivedID -= HandleLocalPlayerReceivedId;
                nm.onPlayerJoined -= HandleServerPlayerJoined;
                nm.onPlayerLeft -= HandleServerPlayerLeft;

                if (nm.TryGetModule<ScenePlayersModule>(true, out var scenePlayersModule))
                {
                    scenePlayersModule.onPlayerLoadedScene -= HandlePlayerLoadedScene;
                }
            }

            if (_playerRegistry != null)
            {
                _playerRegistry.OnRoleAssigned -= HandleRoleAssigned;
            }

            base.OnDestroy();
        }

        private void ResolvePlayerRegistry()
        {
            if (_playerRegistry != null) return;

            var container = GameLifetimeScope.Instance != null ? GameLifetimeScope.Instance.Container : null;
            if (container != null)
            {
                try
                {
                    _playerRegistry = container.Resolve<IPlayerRegistry>();
                }
                catch { }
            }
        }

        private void HandleLocalPlayerReceivedId(PlayerID localPlayer)
        {
            if (!isServer) return;

            var legs = Object.FindFirstObjectByType<LegsController>();
            if (legs != null && legs.TryGetComponent<NetworkIdentity>(out var legsIdentity))
            {
                if (!legsIdentity.hasOwner || legsIdentity.owner == PlayerID.Server)
                {
                    legsIdentity.GiveOwnership(localPlayer);
                }
            }
        }

        private void HandleServerPlayerJoined(PlayerID player, bool isReconnect, bool asServer)
        {
            if (!asServer) return;

            ResolvePlayerRegistry();

            var nm = networkManager != null ? networkManager : NetworkManager.main;
            bool isHost = player.isServer || (nm != null && nm.isLocalPlayerReady && nm.localPlayer == player);
            int playerIdInt = (int)player.id.value;

            PlayerRole assignedRole = PlayerRole.None;
            if (_playerRegistry != null)
            {
                assignedRole = _playerRegistry.GetRoleForPlayer(playerIdInt);
            }

            if (assignedRole == PlayerRole.Legs || (assignedRole == PlayerRole.None && isHost))
            {
                var existingLegs = Object.FindFirstObjectByType<LegsController>();
                if (existingLegs != null && existingLegs.TryGetComponent<NetworkIdentity>(out var legsId))
                {
                    legsId.GiveOwnership(player);
                }
                _playerRegistry?.TryAssignRole(playerIdInt, PlayerRole.Legs);
            }
            else if (assignedRole == PlayerRole.Torso || (assignedRole == PlayerRole.None && !isHost))
            {
                var existingTorso = Object.FindFirstObjectByType<TorsoController>();
                if (existingTorso != null && existingTorso.TryGetComponent<NetworkIdentity>(out var torsoId))
                {
                    torsoId.GiveOwnership(player);
                }
                _playerRegistry?.TryAssignRole(playerIdInt, PlayerRole.Torso);
            }
        }

        private void HandleServerPlayerLeft(PlayerID player, bool asServer)
        {
            if (!asServer || !isServer) return;

            int playerIdInt = (int)player.id.value;
            _spawnedPlayers.Remove(playerIdInt);

            var existingLegs = Object.FindFirstObjectByType<LegsController>();
            if (existingLegs != null && existingLegs.TryGetComponent<NetworkIdentity>(out var legsId))
            {
                if (legsId.owner.HasValue && legsId.owner.Value == player)
                {
                    legsId.RemoveOwnership();
                }
            }

            var existingTorso = Object.FindFirstObjectByType<TorsoController>();
            if (existingTorso != null && existingTorso.TryGetComponent<NetworkIdentity>(out var torsoId))
            {
                if (torsoId.owner.HasValue && torsoId.owner.Value == player)
                {
                    torsoId.RemoveOwnership();
                }
            }
        }

        public void SwapRolesOnServer()
        {
            if (!isServer) return;

            var legs = Object.FindFirstObjectByType<LegsController>();
            var torso = Object.FindFirstObjectByType<TorsoController>();

            if (legs == null || torso == null) return;

            if (!legs.TryGetComponent<NetworkIdentity>(out var legsId) ||
                !torso.TryGetComponent<NetworkIdentity>(out var torsoId)) return;

            var legsOwner = legsId.owner;
            var torsoOwner = torsoId.owner;

            if (legsOwner.HasValue && torsoOwner.HasValue)
            {
                legsId.GiveOwnership(torsoOwner.Value);
                torsoId.GiveOwnership(legsOwner.Value);
            }
            else if (legsOwner.HasValue && !torsoOwner.HasValue)
            {
                legsId.RemoveOwnership();
                torsoId.GiveOwnership(legsOwner.Value);
            }
            else if (!legsOwner.HasValue && torsoOwner.HasValue)
            {
                torsoId.RemoveOwnership();
                legsId.GiveOwnership(torsoOwner.Value);
            }
        }

        private PlayerRole DetermineRoleForPlayer(PlayerID player)
        {
            int playerIdInt = (int)player.id.value;
            ResolvePlayerRegistry();
            if (_playerRegistry != null)
            {
                var existingRole = _playerRegistry.GetRoleForPlayer(playerIdInt);
                if (existingRole != PlayerRole.None)
                {
                    return existingRole;
                }
            }

            var nm = networkManager != null ? networkManager : NetworkManager.main;
            bool isHost = player.isServer || (nm != null && nm.isLocalPlayerReady && nm.localPlayer == player);

            var existingLegs = Object.FindFirstObjectByType<LegsController>();
            var existingTorso = Object.FindFirstObjectByType<TorsoController>();

            bool hasLegs = existingLegs != null;
            bool hasTorso = existingTorso != null;

            bool legsOwnedByOther = hasLegs && existingLegs.TryGetComponent<NetworkIdentity>(out var legsId) && legsId.hasOwner && legsId.owner.Value != player && !legsId.owner.Value.isServer;
            bool torsoOwnedByOther = hasTorso && existingTorso.TryGetComponent<NetworkIdentity>(out var torsoId) && torsoId.hasOwner && torsoId.owner.Value != player && !torsoId.owner.Value.isServer;

            PlayerRole role;
            if (isHost)
            {
                role = (!hasLegs || !legsOwnedByOther) ? PlayerRole.Legs : (hasTorso && torsoOwnedByOther ? PlayerRole.Observer : PlayerRole.Torso);
            }
            else
            {
                if (!hasTorso || !torsoOwnedByOther)
                {
                    role = PlayerRole.Torso;
                }
                else if (!hasLegs || !legsOwnedByOther)
                {
                    role = PlayerRole.Legs;
                }
                else
                {
                    role = PlayerRole.Observer;
                }
            }

            _playerRegistry?.TryAssignRole(playerIdInt, role);
            return role;
        }

        private void HandlePlayerLoadedScene(PlayerID player, SceneID scene, bool asServer)
        {
            if (!asServer || !isServer) return;
            if (scene != _cachedSceneId) return;

            int playerIdInt = (int)player.id.value;
            if (_spawnedPlayers.Contains(playerIdInt))
            {
                return;
            }

            // Immediately mark as spawned BEFORE role determination to prevent re-entrant calls
            _spawnedPlayers.Add(playerIdInt);

            PlayerRole role = DetermineRoleForPlayer(player);

            SpawnPlayerForPlayer(player, role);

#if UNITY_EDITOR
            EnsureEditorBuddySpawned();
#endif
        }

#if UNITY_EDITOR
        private void EnsureEditorBuddySpawned()
        {
            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null && !nm.isOffline && (nm.isServer || nm.isClient))
            {
                return;
            }

            if (_playerRegistry != null && _playerRegistry.ConnectedPlayers.Count > 1)
            {
                return;
            }

            if (_spawnLegsInEditor && Object.FindFirstObjectByType<LegsController>() == null)
            {
                SpawnPlayerForRole(-1, PlayerRole.Legs);
            }

            if (_spawnTorsoInEditor && Object.FindFirstObjectByType<TorsoController>() == null)
            {
                SpawnPlayerForRole(-2, PlayerRole.Torso);
            }
        }
#endif

        private void HandleRoleAssigned(PlayerSlot slot)
        {
            if (!isServer) return;

            var nm = networkManager != null ? networkManager : NetworkManager.main;
            if (nm != null && nm.TryGetModule<ScenePlayersModule>(true, out var scenePlayersModule))
            {
                if (scenePlayersModule.TryGetPlayersInScene(_cachedSceneId, out var playersInScene))
                {
                    foreach (var player in playersInScene)
                    {
                        if ((int)player.id.value == slot.PlayerId)
                        {
                            if (_spawnedPlayers.Contains(slot.PlayerId))
                            {
                                SpawnPlayerForPlayer(player, slot.Role);
                            }
                            else
                            {
                                HandlePlayerLoadedScene(player, _cachedSceneId, true);
                            }
                            return;
                        }
                    }
                }
            }
        }

        private GameObject SpawnPlayerForPlayer(PlayerID player, PlayerRole role)
        {
            var nm = networkManager != null ? networkManager : NetworkManager.main;
            bool canNetworkSpawn = nm != null && nm.isServer;

            // Revoke residual ownership if reassigned to Observer/None
            if (role == PlayerRole.Observer || role == PlayerRole.None)
            {
                if (canNetworkSpawn)
                {
                    var existingLegs = Object.FindFirstObjectByType<LegsController>();
                    if (existingLegs != null && existingLegs.TryGetComponent<NetworkIdentity>(out var legsId) && legsId.owner.HasValue && legsId.owner.Value == player)
                    {
                        legsId.RemoveOwnership();
                    }

                    var existingTorso = Object.FindFirstObjectByType<TorsoController>();
                    if (existingTorso != null && existingTorso.TryGetComponent<NetworkIdentity>(out var torsoId) && torsoId.owner.HasValue && torsoId.owner.Value == player)
                    {
                        torsoId.RemoveOwnership();
                    }
                }
                return null;
            }

            // Strict single-instance guard: strictly one Legs and one Torso per room
            if (role == PlayerRole.Legs)
            {
                var existingLegs = Object.FindFirstObjectByType<LegsController>();
                if (existingLegs != null)
                {
                    if (canNetworkSpawn && existingLegs.TryGetComponent<NetworkIdentity>(out var id))
                    {
                        id.GiveOwnership(player);
                    }
                    return existingLegs.gameObject;
                }
            }
            else if (role == PlayerRole.Torso)
            {
                var existingTorso = Object.FindFirstObjectByType<TorsoController>();
                if (existingTorso != null)
                {
                    if (canNetworkSpawn && existingTorso.TryGetComponent<NetworkIdentity>(out var id))
                    {
                        id.GiveOwnership(player);
                    }
                    return existingTorso.gameObject;
                }
            }

            GameObject prefabToSpawn = null;
            if (role == PlayerRole.Legs)
            {
                prefabToSpawn = _legsPrefab;
            }
            else if (role == PlayerRole.Torso)
            {
                prefabToSpawn = _torsoPrefab;
            }

            if (prefabToSpawn == null)
            {
                return null;
            }

            Vector3 spawnPos = Vector3.zero;
            Quaternion spawnRot = Quaternion.identity;

            if (_spawnPointManager != null)
            {
                var point = _spawnPointManager.GetSpawnPoint(role);
                if (point != null)
                {
                    spawnPos = point.Position;
                    spawnRot = point.Rotation;
                }
            }

            GameObject instance;
            if (canNetworkSpawn)
            {
                instance = UnityProxy.Instantiate(prefabToSpawn, spawnPos, spawnRot, gameObject.scene);
                if (instance == null)
                {
                    instance = Instantiate(prefabToSpawn, spawnPos, spawnRot);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance, gameObject.scene);
                }
            }
            else
            {
                instance = UnityProxy.InstantiateDirectly(prefabToSpawn, spawnPos, spawnRot);
                if (instance == null)
                {
                    instance = UnityEngine.Object.Instantiate(prefabToSpawn, spawnPos, spawnRot);
                }
            }

            if (instance == null)
            {
                return null;
            }

            try
            {
                _prefabInjector?.InjectExisting(instance);
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
            }

            if (instance.TryGetComponent<NetworkIdentity>(out var identity))
            {
                if (canNetworkSpawn && nm != null && !identity.IsSpawned(nm.isServer))
                {
                    nm.Spawn(instance);
                }

                if (canNetworkSpawn && nm != null)
                {
                    identity.GiveOwnership(player);
                }
            }

            return instance;
        }

        public GameObject SpawnPlayerForRole(int playerId, PlayerRole role)
        {
            PlayerID pid;
            if (playerId >= 0)
            {
                pid = new PlayerID((ulong)playerId, false);
            }
            else
            {
                var nm = networkManager != null ? networkManager : NetworkManager.main;
                if (nm != null && !nm.isOffline && nm.isServer)
                {
                    pid = PlayerID.Server;
                }
                else
                {
                    pid = nm != null && nm.isLocalPlayerReady ? nm.localPlayer : PlayerID.Server;
                }
            }
            return SpawnPlayerForPlayer(pid, role);
        }

        [Button("Spawn Piernas (Test)")]
        private void TestSpawnLegs()
        {
            SpawnPlayerForRole(-1, PlayerRole.Legs);
        }

        [Button("Spawn Torso (Test)")]
        private void TestSpawnTorso()
        {
            SpawnPlayerForRole(-2, PlayerRole.Torso);
        }
    }
}
