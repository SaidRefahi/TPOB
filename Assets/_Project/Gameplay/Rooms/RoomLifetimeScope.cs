using Game.Core.Events;
using Game.Core.Interfaces;
using Game.Gameplay.Spawning;
using Game.Network.Scopes;
using Game.Network.Services;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Game.Gameplay.Rooms
{
    [DisallowMultipleComponent]
    public class RoomLifetimeScope : LifetimeScope
    {
        [SerializeField] private RoomController _roomController;
        [SerializeField] private SpawnPointManager _spawnPointManager;
        [SerializeField] private TPOBPlayerSpawner _playerSpawner;
        [SerializeField] private Game.Gameplay.Player.Robot.RobotCoordinator _robotCoordinator;
        [SerializeField] private Game.Gameplay.Camera.CameraController _cameraController;
        [SerializeField] private Game.Network.Events.NetworkEventRelay _networkEventRelay;
        [SerializeField] private Game.Network.Audio.NetworkAudioRelay _networkAudioRelay;

        protected override LifetimeScope FindParent()
        {
            var parent = FindFirstObjectByType<GameLifetimeScope>();
            if (parent != null)
            {
                if (parent.Container == null)
                {
                    try
                    {
                        parent.Build();
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogWarning($"[RoomLifetimeScope] Parent GameLifetimeScope.Build() deferred or failed: {ex.Message}");
                    }
                }

                if (parent.Container != null)
                {
                    return parent;
                }
            }
            return null;
        }

        protected override void Configure(IContainerBuilder builder)
        {
            if (FindParent() == null)
            {
                builder.Register<GameEventBus>(Lifetime.Singleton).As<IGameEventBus>();
                builder.Register<GameManager>(Lifetime.Singleton).As<IGameManager>();
                builder.Register<NetworkService>(Lifetime.Singleton).As<INetworkService>();
                builder.Register<PlayerRegistry>(Lifetime.Singleton).As<IPlayerRegistry>();

                var lm = FindFirstObjectByType<LevelManager>();
                if (lm != null) builder.RegisterComponent(lm).As<ILevelManager>();

                var audioService = FindFirstObjectByType<Game.Core.Audio.AudioService>();
                if (audioService == null)
                {
                    audioService = gameObject.AddComponent<Game.Core.Audio.AudioService>();
                }
                builder.RegisterComponent(audioService).As<IAudioService>();
                audioService.PlayMusic(Game.Core.Enums.MusicTrack.Level, 0.5f);
            }

            var roomCtrl = _roomController != null ? _roomController : GetComponent<RoomController>();
            if (roomCtrl == null)
            {
                roomCtrl = FindFirstObjectByType<RoomController>();
            }

            if (roomCtrl != null)
            {
                builder.RegisterComponent(roomCtrl).As<IRoomController>();
            }
            else
            {
                builder.Register<NullRoomController>(Lifetime.Scoped).As<IRoomController>();
            }

            var spawnPointMgr = _spawnPointManager != null ? _spawnPointManager : GetComponent<SpawnPointManager>();
            if (spawnPointMgr == null)
            {
                spawnPointMgr = FindFirstObjectByType<SpawnPointManager>();
            }

            if (spawnPointMgr != null)
            {
                builder.RegisterComponent(spawnPointMgr);
            }

            var playerSpawner = _playerSpawner != null ? _playerSpawner : FindFirstObjectByType<TPOBPlayerSpawner>();
            if (playerSpawner != null)
            {
                builder.RegisterComponent(playerSpawner);
            }

            var robotCoordinator = _robotCoordinator != null ? _robotCoordinator : FindFirstObjectByType<Game.Gameplay.Player.Robot.RobotCoordinator>();
            if (robotCoordinator != null)
            {
                builder.RegisterComponent(robotCoordinator).As<IRobotCoordinator>();
            }
            else
            {
                builder.Register<NullRobotCoordinator>(Lifetime.Scoped).As<IRobotCoordinator>();
            }

            // Network Prefab Injector scoped to this room container
            builder.Register<Game.Network.Injection.NetworkPrefabInjector>(Lifetime.Scoped).As<Game.Network.Injection.INetworkPrefabInjector>();

            var cameraController = _cameraController != null ? _cameraController : FindFirstObjectByType<Game.Gameplay.Camera.CameraController>();
            if (cameraController != null)
            {
                builder.RegisterComponent(cameraController).As<ICameraCoordinator>();

                var wallCoordinator = cameraController.GetComponent<Game.Gameplay.Camera.WallTransparencyCoordinator>();
                if (wallCoordinator == null)
                {
                    wallCoordinator = cameraController.gameObject.AddComponent<Game.Gameplay.Camera.WallTransparencyCoordinator>();
                }
                builder.RegisterComponent(wallCoordinator);
            }
            else
            {
                builder.Register<NullCameraCoordinator>(Lifetime.Scoped).As<ICameraCoordinator>();
            }

            var eventRelay = _networkEventRelay != null ? _networkEventRelay : FindFirstObjectByType<Game.Network.Events.NetworkEventRelay>();
            if (eventRelay != null)
            {
                builder.RegisterComponent(eventRelay).As<INetworkEventRelay>();
            }
            else
            {
                builder.Register<NullNetworkEventRelay>(Lifetime.Scoped).As<INetworkEventRelay>();
            }

            var hud = FindFirstObjectByType<Game.Network.UI.ConnectionHUD>();
            if (hud != null)
            {
                builder.RegisterComponent(hud);
            }

            var roomCompletion = FindFirstObjectByType<RoomCompletion>();
            if (roomCompletion != null)
            {
                builder.RegisterComponent(roomCompletion);
            }

            var checkpointSystem = FindFirstObjectByType<Game.Gameplay.Checkpoints.CheckpointSystem>();
            if (checkpointSystem != null)
            {
                builder.RegisterComponent(checkpointSystem).As<ICheckpointSystem>();
            }
            else
            {
                builder.Register<NullCheckpointSystem>(Lifetime.Scoped).As<ICheckpointSystem>();
            }

            var respawnCoordinator = FindFirstObjectByType<Game.Gameplay.Player.Death.RespawnCoordinator>();
            if (respawnCoordinator != null)
            {
                builder.RegisterComponent(respawnCoordinator).As<IRespawnCoordinator>();
            }
            else
            {
                builder.Register<NullRespawnCoordinator>(Lifetime.Scoped).As<IRespawnCoordinator>();
            }

            var exitTrigger = FindFirstObjectByType<RoomExitTrigger>();
            if (exitTrigger != null)
            {
                builder.RegisterComponent(exitTrigger);
            }

            var audioRelay = _networkAudioRelay != null ? _networkAudioRelay : FindFirstObjectByType<Game.Network.Audio.NetworkAudioRelay>();
            if (audioRelay != null)
            {
                builder.RegisterComponent(audioRelay);
            }
        }

        private sealed class NullRoomController : IRoomController
        {
            public Game.Core.Enums.RoomState CurrentState => Game.Core.Enums.RoomState.Active;
            public int RoomIndex => 0;
            public string RoomName => "FallbackRoom";
            public event System.Action<Game.Core.Enums.RoomState> OnRoomStateChanged { add { } remove { } }
            public void ActivateRoom() { }
            public void CompleteRoom() { }
            public void ResetRoom() { }
        }

        private sealed class NullCameraCoordinator : ICameraCoordinator
        {
            public bool IsFused => false;
            public void RegisterTargets(Transform legs, Transform torso) { }
            public void SetFused(bool isFused) { }
            public void TriggerImpulse(Vector3 velocity, float force = 1f) { }
        }

        private sealed class NullNetworkEventRelay : INetworkEventRelay
        {
            public bool IsRelayingFromNetwork => false;
            public void BroadcastPlayerDied(PlayerDiedEvent evt) { }
            public void BroadcastPlayerRespawned(PlayerRespawnedEvent evt) { }
            public void BroadcastRoomCompleted(RoomCompletedEvent evt) { }
            public void BroadcastRobotFused(RobotFusedEvent evt) { }
            public void BroadcastRobotSeparated(RobotSeparatedEvent evt) { }
        }
    }
}
