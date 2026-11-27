using System;
using Game.Core.Enums;
using Game.Core.Events;
using Game.Core.Interfaces;
using Game.Network.Services;
using NUnit.Framework;

namespace Game.Editor.Tests
{
    [TestFixture]
    public sealed class NetworkServicesUnitTests
    {
        private sealed class FakeNetworkService : INetworkService
        {
            public bool IsServer { get; set; } = true;
            public bool IsClient { get; set; } = true;
            public bool IsConnected { get; set; }
            public int LocalPlayerId { get; set; } = 1;
            public string ServerAddress { get; set; } = "127.0.0.1";
            public ushort ServerPort { get; set; } = 5000;
            public string RoomName { get; set; } = "TEST-ROOM";
            public string ConnectionRouteSummary => IsConnected ? "Host (Local RAM)" : "Offline";
            public int CurrentPingMs => 0;

            public event Action OnConnected;
            public event Action OnDisconnected;
            public event Action<int, bool> OnPlayerConnected;
            public event Action<int> OnPlayerDisconnected;

            public void StartHost() => SimulateConnect();
            public void StartHost(ushort port) => SimulateConnect();
            public void StartHostWithRoom(string roomName) => SimulateConnect();
            public void StartClient() => SimulateConnect();
            public void StartClient(string address, ushort port) => SimulateConnect();
            public void StartClientWithRoom(string roomName) => SimulateConnect();

            public void Disconnect()
            {
                IsConnected = false;
                OnDisconnected?.Invoke();
            }

            public void SimulateConnect()
            {
                IsConnected = true;
                OnConnected?.Invoke();
            }

            public void SimulatePlayerJoined(int playerId, bool isLocal)
            {
                OnPlayerConnected?.Invoke(playerId, isLocal);
            }

            public void SimulatePlayerLeft(int playerId)
            {
                OnPlayerDisconnected?.Invoke(playerId);
            }
        }

        #region 1. GameManager State Machine Tests

        [Test]
        public void GameManager_TransitionsToLobbyOnConnect_AndBackToBootingOnDisconnect()
        {
            var net = new FakeNetworkService();
            var bus = new GameEventBus();
            using var gm = new GameManager(net, bus);

            Assert.AreEqual(GameState.Booting, gm.CurrentState);

            GameState lastPublishedState = GameState.Booting;
            bus.Subscribe<GameStateChangedEvent>(evt => lastPublishedState = evt.NewState);

            net.SimulateConnect();
            Assert.AreEqual(GameState.Lobby, gm.CurrentState);
            Assert.AreEqual(GameState.Lobby, lastPublishedState);

            gm.ChangeState(GameState.InGame);
            Assert.AreEqual(GameState.InGame, gm.CurrentState);

            net.Disconnect();
            Assert.AreEqual(GameState.Booting, gm.CurrentState);
            Assert.AreEqual(GameState.Booting, lastPublishedState);
        }

        #endregion

        #region 2. PlayerRegistry Role Assignment & Swap Tests

        [Test]
        public void PlayerRegistry_AssignsLegsThenTorsoThenObserver_AndHandlesSwapAndDisconnect()
        {
            var net = new FakeNetworkService { LocalPlayerId = 10 };
            var bus = new GameEventBus();
            using var registry = new PlayerRegistry(net, bus);

            net.SimulatePlayerJoined(10, isLocal: true);
            net.SimulatePlayerJoined(20, isLocal: false);
            net.SimulatePlayerJoined(30, isLocal: false);

            Assert.AreEqual(PlayerRole.Legs, registry.GetRoleForPlayer(10));
            Assert.AreEqual(PlayerRole.Legs, registry.LocalRole);
            Assert.AreEqual(PlayerRole.Torso, registry.GetRoleForPlayer(20));
            Assert.AreEqual(PlayerRole.Observer, registry.GetRoleForPlayer(30));

            // SwapRoles exchanges player 10 and player 20
            registry.SwapRoles();
            Assert.AreEqual(PlayerRole.Torso, registry.GetRoleForPlayer(10));
            Assert.AreEqual(PlayerRole.Torso, registry.LocalRole);
            Assert.AreEqual(PlayerRole.Legs, registry.GetRoleForPlayer(20));

            // Disconnect player 20 frees Legs role for next joiner
            net.SimulatePlayerLeft(20);
            Assert.AreEqual(PlayerRole.None, registry.GetRoleForPlayer(20));

            net.SimulatePlayerJoined(40, isLocal: false);
            Assert.AreEqual(PlayerRole.Legs, registry.GetRoleForPlayer(40));
        }

        #endregion

        #region 3. LobbyService State & Readiness Tests

        private bool _bothReadyNotified;
        private int _selectedRoomNotified;

        private void HandleBothReadyChanged(bool ready)
        {
            _bothReadyNotified = ready;
        }

        private void HandleSelectedRoomChanged(int room)
        {
            _selectedRoomNotified = room;
        }

        [Test]
        public void LobbyService_UpdateLobbyState_ComputesAreBothPlayersReadyCorrectly()
        {
            var lobby = new LobbyService();
            _bothReadyNotified = false;
            _selectedRoomNotified = -1;

            lobby.OnBothPlayersReadyStatusChanged += HandleBothReadyChanged;
            lobby.OnSelectedRoomChanged += HandleSelectedRoomChanged;

            Assert.IsFalse(lobby.AreBothPlayersReady);

            lobby.UpdateLobbyState(legsId: 1, legsReady: true, torsoId: 2, torsoReady: false, selectedRoomIndex: 2);
            Assert.IsFalse(lobby.AreBothPlayersReady);
            Assert.IsFalse(_bothReadyNotified);
            Assert.AreEqual(2, _selectedRoomNotified);

            lobby.UpdateLobbyState(legsId: 1, legsReady: true, torsoId: 2, torsoReady: true, selectedRoomIndex: 2);
            Assert.IsTrue(lobby.AreBothPlayersReady);
            Assert.IsTrue(_bothReadyNotified);

            lobby.ResetState();
            Assert.IsFalse(lobby.AreBothPlayersReady);
            Assert.AreEqual(-1, lobby.LegsPlayerId);
            Assert.AreEqual(-1, lobby.TorsoPlayerId);
            Assert.AreEqual(0, lobby.SelectedRoomIndex);

            lobby.OnBothPlayersReadyStatusChanged -= HandleBothReadyChanged;
            lobby.OnSelectedRoomChanged -= HandleSelectedRoomChanged;
        }

        #endregion

        #region 4. NetworkAudioRelay Echo-Storm Prevention Tests

        private sealed class FakeAudioService : IAudioService
        {
            public int PlaySfxCount { get; private set; }
            public AudioCue LastCue { get; private set; }
            public float MasterVolume { get; private set; } = 1f;
            public float SfxVolume { get; private set; } = 1f;
            public float MusicVolume { get; private set; } = 1f;

            public void PlaySfx(AudioCue cue, UnityEngine.Vector3 position, float volume = 1f, float pitch = 1f)
            {
                PlaySfxCount++;
                LastCue = cue;
            }

            public void PlayLocalSfx(AudioCue cue, float volume = 1f, float pitch = 1f)
            {
                PlaySfxCount++;
                LastCue = cue;
            }

            public void PlayMusic(MusicTrack track, float fadeDuration = 1.2f) { }
            public void StopMusic(float fadeDuration = 1.2f) { }
            public void SetMusicDucked(bool ducked, float fadeDuration = 0.3f) { }
            public void SetMasterVolume(float volume) => MasterVolume = volume;
            public void SetSfxVolume(float volume) => SfxVolume = volume;
            public void SetMusicVolume(float volume) => MusicVolume = volume;
        }

        private sealed class FakeEventRelay : INetworkEventRelay
        {
            public bool IsRelayingFromNetwork { get; set; }
            public void BroadcastPlayerDied(PlayerDiedEvent evt) { }
            public void BroadcastPlayerRespawned(PlayerRespawnedEvent evt) { }
            public void BroadcastRoomCompleted(RoomCompletedEvent evt) { }
            public void BroadcastRobotFused(RobotFusedEvent evt) { }
            public void BroadcastRobotSeparated(RobotSeparatedEvent evt) { }
        }

        [Test]
        public void NetworkAudioRelay_PlaysDomainEventsLocally_AndRespectsRelayingFlag()
        {
            var go = new UnityEngine.GameObject("TestAudioRelay");
            try
            {
                var bus = new GameEventBus();
                var audio = new FakeAudioService();
                var relayStub = new FakeEventRelay { IsRelayingFromNetwork = true };

                var audioRelay = go.AddComponent<Game.Network.Audio.NetworkAudioRelay>();
                audioRelay.Construct(audio, bus, relayStub);

                bus.Publish(new RobotFusedEvent(UnityEngine.Vector3.zero));
                Assert.AreEqual(1, audio.PlaySfxCount);
                Assert.AreEqual(AudioCue.Dock, audio.LastCue);

                bus.Publish(new AudioCueEvent(AudioCue.Kick, UnityEngine.Vector3.one, 1f, 1f, localOnly: true));
                Assert.AreEqual(2, audio.PlaySfxCount);
                Assert.AreEqual(AudioCue.Kick, audio.LastCue);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        #endregion

        #region 5. Online Transport Routing & Endpoint Classification Tests

        [Test]
        public void NetworkService_TryParseDirectEndpoint_DistinguishesRoomCodesFromIpAndLocalhost()
        {
            Assert.IsFalse(NetworkService.TryParseDirectEndpoint("TPOB-4821", 5000, out _, out _));
            Assert.IsFalse(NetworkService.TryParseDirectEndpoint("4821", 5000, out _, out _));
            Assert.IsFalse(NetworkService.TryParseDirectEndpoint(string.Empty, 5000, out _, out _));

            Assert.IsTrue(NetworkService.TryParseDirectEndpoint("127.0.0.1", 5000, out string loopbackIp, out ushort loopbackPort));
            Assert.AreEqual("127.0.0.1", loopbackIp);
            Assert.AreEqual(5000, loopbackPort);

            Assert.IsTrue(NetworkService.TryParseDirectEndpoint("192.168.1.45:7777", 5000, out string lanIp, out ushort lanPort));
            Assert.AreEqual("192.168.1.45", lanIp);
            Assert.AreEqual(7777, lanPort);

            Assert.IsTrue(NetworkService.TryParseDirectEndpoint("localhost:6000", 5000, out string localHostIp, out ushort localHostPort));
            Assert.AreEqual("127.0.0.1", localHostIp);
            Assert.AreEqual(6000, localHostPort);
        }

        [Test]
        public void NetworkService_CompositeTransportRouting_IsolatesHostOnLocalAndRoutesClientCleanly()
        {
            var go = new UnityEngine.GameObject("TestNetworkManager");
            try
            {
                var nm = go.AddComponent<PurrNet.NetworkManager>();
                var local = go.AddComponent<PurrNet.Transports.LocalTransport>();
                var purr = go.AddComponent<PurrNet.Transports.PurrTransport>();
                var udp = go.AddComponent<PurrNet.Transports.UDPTransport>();
                var composite = go.AddComponent<PurrNet.Transports.CompositeTransport>();

                var compositeSo = new UnityEditor.SerializedObject(composite);
                var transportsProp = compositeSo.FindProperty("_transports");
                transportsProp.arraySize = 3;
                transportsProp.GetArrayElementAtIndex(0).objectReferenceValue = local;
                transportsProp.GetArrayElementAtIndex(1).objectReferenceValue = purr;
                transportsProp.GetArrayElementAtIndex(2).objectReferenceValue = udp;
                compositeSo.ApplyModifiedPropertiesWithoutUndo();

                var nmSo = new UnityEditor.SerializedObject(nm);
                nmSo.FindProperty("_transport").objectReferenceValue = composite;
                nmSo.FindProperty("_tickRate").intValue = 50;
                nmSo.ApplyModifiedPropertiesWithoutUndo();

                using var service = new NetworkService(new GameEventBus());
                service.BindManager(nm);
                service.RoomName = "TPOB-9123";

                var hostClientTransport = service.ConfigureHostTransports();
                Assert.AreSame(local, hostClientTransport, "Host's own local client must connect via in-memory LocalTransport.");
                Assert.IsTrue(purr.attemptDirectConnection);
                Assert.IsFalse(purr.hasRegionAndHost, "Host setup must clear hardcoded region/host so auto-ping relay selection runs.");

                var onlineClientTransport = service.ConfigureClientTransports();
                Assert.AreSame(purr, onlineClientTransport, "Room code join must route client via PurrTransport.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        #endregion
    }
}
