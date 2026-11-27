using Game.Core.Enums;
using Game.Core.Events;
using Game.Core.Interfaces;
using Game.Core.Structs;
using Game.Network.Scopes;
using PurrNet;
using TriInspector;
using UnityEngine;
using VContainer;

namespace Game.Network.Audio
{
    [DisallowMultipleComponent]
    [DeclareBoxGroup("Audio Relay")]
    public sealed class NetworkAudioRelay : NetworkBehaviour
    {
        private IAudioService _audioService;
        private IGameEventBus _eventBus;
        private INetworkEventRelay _eventRelay;
        private bool _isSubscribed;

        [Inject]
        public void Construct(IAudioService audioService = null, IGameEventBus eventBus = null, INetworkEventRelay eventRelay = null)
        {
            UnsubscribeEvents();

            _audioService = audioService;
            _eventBus = eventBus;
            _eventRelay = eventRelay;

            if (isActiveAndEnabled)
            {
                SubscribeEvents();
            }
        }

        private void Start()
        {
            ResolveDependenciesIfNeeded();

            if (isActiveAndEnabled)
            {
                SubscribeEvents();
            }
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void ResolveDependenciesIfNeeded()
        {
            if (_audioService == null)
            {
                _audioService = FindFirstObjectByType<Game.Core.Audio.AudioService>();
            }

            if (GameLifetimeScope.Instance != null && GameLifetimeScope.Instance.Container != null)
            {
                if (_eventBus == null)
                {
                    try { _eventBus = GameLifetimeScope.Instance.Container.Resolve<IGameEventBus>(); } catch { }
                }

                if (_eventRelay == null)
                {
                    try { _eventRelay = GameLifetimeScope.Instance.Container.Resolve<INetworkEventRelay>(); } catch { }
                }
            }

            if (_eventRelay == null)
            {
                _eventRelay = FindFirstObjectByType<Game.Network.Events.NetworkEventRelay>();
            }
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed || _eventBus == null) return;
            _isSubscribed = true;

            _eventBus.Subscribe<AudioCueEvent>(HandleAudioCueEvent);
            _eventBus.Subscribe<RobotFusedEvent>(HandleRobotFused);
            _eventBus.Subscribe<RobotSeparatedEvent>(HandleRobotSeparated);
            _eventBus.Subscribe<RoomCompletedEvent>(HandleRoomCompleted);
            _eventBus.Subscribe<PlayerDiedEvent>(HandlePlayerDied);
            _eventBus.Subscribe<PlayerRespawnedEvent>(HandlePlayerRespawned);
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed || _eventBus == null)
            {
                _isSubscribed = false;
                return;
            }

            _isSubscribed = false;
            _eventBus.Unsubscribe<AudioCueEvent>(HandleAudioCueEvent);
            _eventBus.Unsubscribe<RobotFusedEvent>(HandleRobotFused);
            _eventBus.Unsubscribe<RobotSeparatedEvent>(HandleRobotSeparated);
            _eventBus.Unsubscribe<RoomCompletedEvent>(HandleRoomCompleted);
            _eventBus.Unsubscribe<PlayerDiedEvent>(HandlePlayerDied);
            _eventBus.Unsubscribe<PlayerRespawnedEvent>(HandlePlayerRespawned);
        }

        public void PlayLocalAudio(AudioCue cue, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (_audioService == null)
            {
                _audioService = FindFirstObjectByType<Game.Core.Audio.AudioService>();
            }

            _audioService?.PlaySfx(cue, position, volume, pitch);
        }

        public void PlayNetworkAudio(AudioCue cue, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (!isSpawned)
            {
                PlayLocalAudio(cue, position, volume, pitch);
                return;
            }

            var payload = new NetworkAudioPayload(cue, position, volume, pitch);
            if (!isServer)
            {
                PlayAudioServerRpc(payload);
            }
            else
            {
                PlayAudioObserversRpc(payload);
            }
        }

        [ServerRpc(requireOwnership: false)]
        private void PlayAudioServerRpc(NetworkAudioPayload payload)
        {
            PlayAudioObserversRpc(payload);
        }

        [ObserversRpc(runLocally: true, bufferLast: false)]
        private void PlayAudioObserversRpc(NetworkAudioPayload payload)
        {
            PlayLocalAudio(payload.Cue, payload.Position, payload.Volume, payload.Pitch);
        }

        private void HandleAudioCueEvent(AudioCueEvent evt)
        {
            if (evt.LocalOnly || (_eventRelay != null && _eventRelay.IsRelayingFromNetwork))
            {
                PlayLocalAudio(evt.Cue, evt.Position, evt.Volume, evt.Pitch);
                return;
            }

            PlayNetworkAudio(evt.Cue, evt.Position, evt.Volume, evt.Pitch);
        }

        // Domain events below are already synchronized to all clients via NetworkEventRelay.
        // Playing them locally on each machine avoids the N+1 client->server->all-clients RPC echo storm.
        private void HandleRobotFused(RobotFusedEvent evt)
        {
            PlayLocalAudio(AudioCue.Dock, evt.FusionPosition, 1f, 1f);
        }

        private void HandleRobotSeparated(RobotSeparatedEvent evt)
        {
            PlayLocalAudio(AudioCue.Undock, evt.SeparationPosition, 1f, 1f);
        }

        private void HandleRoomCompleted(RoomCompletedEvent evt)
        {
            PlayLocalAudio(AudioCue.RoomClear, transform.position, 1f, 1f);
        }

        private void HandlePlayerDied(PlayerDiedEvent evt)
        {
            PlayLocalAudio(AudioCue.PlayerDeath, evt.Position, 1f, 1f);
        }

        private void HandlePlayerRespawned(PlayerRespawnedEvent evt)
        {
            PlayLocalAudio(AudioCue.PlayerRespawn, evt.Position, 1f, 1f);
        }
    }
}
