using System;
using System.Collections.Generic;
using Game.Core.Commands;
using Game.Core.Enums;
using Game.Core.Events;
using Game.Core.Interfaces;
using Game.Core.Localization;
using Game.Core.Packing;
using Game.Core.Settings;
using Game.Core.Structs;
using Game.Gameplay.Player.Commands;
using NUnit.Framework;
using PurrNet;
using PurrNet.Packing;
using UnityEngine;

namespace Game.Editor.Tests
{
    [TestFixture]
    public sealed class CoreDomainUnitTests
    {
        [SetUp]
        public void SetUp()
        {
            NetworkManager.CallAllRegisters();
            GamePackerInitializer.Initialize();
            CommandInvoker.EnsureDefaultHandlersRegistered();
        }

        #region 1. BitPacker Compression & Roundtrip Tests (Client -> Host Packets)

        [Test]
        public void BitPacker_LegsInputData_IdlePacket_CompressesUnderTwoBytes()
        {
            var original = new LegsInputData(Vector2.zero, false, false, false, 0f, sequence: 12);
            using var packer = BitPackerPool.Get();

            original.Write(packer);
            int byteLength = packer.positionInBytes;

            // 8 sequence bits + 3 bool bits + 1 zero-vector bit = 12 bits -> 2 bytes total
            Assert.LessOrEqual(byteLength, 2, $"Expected idle LegsInputData <= 2 bytes, got {byteLength} bytes.");

            packer.ResetPositionAndMode(true);
            LegsInputData unpacked = default;
            unpacked.Read(packer);

            Assert.AreEqual(12, unpacked.Sequence);
            Assert.AreEqual(Vector2.zero, unpacked.MoveDirection);
            Assert.IsFalse(unpacked.JumpTriggered);
            Assert.IsFalse(unpacked.KickTriggered);
            Assert.IsFalse(unpacked.SprintHeld);
            Assert.AreEqual(0f, unpacked.KickCharge, 0.001f);
        }

        [Test]
        public void BitPacker_LegsInputData_WithMoveAndChargedKick_RoundtripsAccuratelyViaPurrNetPacker()
        {
            var original = new LegsInputData(new Vector2(0.75f, -0.5f), true, true, true, 0.8f, sequence: 200);
            using var packer = BitPackerPool.Get();

            Packer<LegsInputData>.Write(packer, original);
            int byteLength = packer.positionInBytes;

            // 8 sequence + 3 flags + 17 bits quantized Vector2 + 8 bits KickCharge = 36 bits -> 5 bytes
            Assert.LessOrEqual(byteLength, 5, $"Expected full charged LegsInputData <= 5 bytes, got {byteLength} bytes.");

            packer.ResetPositionAndMode(true);
            LegsInputData unpacked = default;
            Packer<LegsInputData>.Read(packer, ref unpacked);

            Assert.AreEqual(200, unpacked.Sequence);
            Assert.IsTrue(unpacked.JumpTriggered);
            Assert.IsTrue(unpacked.KickTriggered);
            Assert.IsTrue(unpacked.SprintHeld);
            Assert.AreEqual(original.MoveDirection.x, unpacked.MoveDirection.x, 0.02f);
            Assert.AreEqual(original.MoveDirection.y, unpacked.MoveDirection.y, 0.02f);
            Assert.AreEqual(original.KickCharge, unpacked.KickCharge, 0.01f);
        }

        [Test]
        public void BitPacker_TorsoInputData_ActiveMoveAndAim_CompressesAndRoundtripsViaPurrNetPacker()
        {
            var original = new TorsoInputData(
                new Vector2(-1f, 1f),
                new Vector2(0.5f, 0.5f),
                grabTriggered: true,
                throwTriggered: false,
                magnetHeld: true,
                interactTriggered: true,
                sequence: 45
            );

            using var packer = BitPackerPool.Get();
            Packer<TorsoInputData>.Write(packer, original);
            int byteLength = packer.positionInBytes;

            // 8 sequence + 4 flags + 17 bits move + 9 bits aim angle = 38 bits -> 5 bytes
            Assert.LessOrEqual(byteLength, 5, $"Expected active TorsoInputData <= 5 bytes, got {byteLength} bytes.");

            packer.ResetPositionAndMode(true);
            TorsoInputData unpacked = default;
            Packer<TorsoInputData>.Read(packer, ref unpacked);

            Assert.AreEqual(45, unpacked.Sequence);
            Assert.IsTrue(unpacked.GrabTriggered);
            Assert.IsFalse(unpacked.ThrowTriggered);
            Assert.IsTrue(unpacked.MagnetHeld);
            Assert.IsTrue(unpacked.InteractTriggered);
            Assert.AreEqual(-0.707f, unpacked.MoveDirection.x, 0.02f);
            Assert.AreEqual(0.707f, unpacked.MoveDirection.y, 0.02f);
            Vector2 expectedUnitAim = original.AimDirection.normalized;
            Assert.AreEqual(expectedUnitAim.x, unpacked.AimDirection.x, 0.02f);
            Assert.AreEqual(expectedUnitAim.y, unpacked.AimDirection.y, 0.02f);
        }

        [Test]
        public void TorsoInputData_HighSensitivityAimVector_PreservesDirectionAngle()
        {
            Vector2 highSensitivityAim = new Vector2(2.4f, 1.2f);
            var original = new TorsoInputData(
                Vector2.zero,
                highSensitivityAim,
                grabTriggered: false,
                throwTriggered: false,
                magnetHeld: false,
                interactTriggered: false,
                sequence: 7
            );

            using var packer = BitPackerPool.Get();
            original.Write(packer);
            packer.ResetPositionAndMode(true);

            TorsoInputData unpacked = default;
            unpacked.Read(packer);

            float angleDelta = Vector2.Angle(highSensitivityAim, unpacked.AimDirection);
            Assert.Less(angleDelta, 1.5f, $"Expected quantized unit aim to preserve angle (< 1.5 deg), got {angleDelta} deg.");
            Assert.AreEqual(7, unpacked.Sequence);
        }

        [Test]
        public void Packer_UnityVector2_PreservesArbitraryLargeCoordinates()
        {
            Vector2 original = new Vector2(123.45f, -678.9f);
            using var packer = BitPackerPool.Get();

            Packer<Vector2>.Write(packer, original);
            packer.ResetPositionAndMode(true);

            Vector2 unpacked = default;
            Packer<Vector2>.Read(packer, ref unpacked);

            Assert.AreEqual(original.x, unpacked.x, 0.0001f);
            Assert.AreEqual(original.y, unpacked.y, 0.0001f);
        }

        [Test]
        public void BitPacker_PlayerCommandPacket_DiscreteCommands_OccupySingleByte()
        {
            byte[] discreteCommands =
            {
                PlayerCommandType.Jump,
                PlayerCommandType.Grab,
                PlayerCommandType.Throw,
                PlayerCommandType.Interact,
                PlayerCommandType.Fuse,
                PlayerCommandType.Separate
            };

            foreach (byte cmdId in discreteCommands)
            {
                var packet = new PlayerCommandPacket(cmdId);
                using var packer = BitPackerPool.Get();

                packet.Write(packer);
                Assert.AreEqual(1, packer.positionInBytes, $"CommandId {cmdId} should occupy exactly 1 byte.");

                packer.ResetPositionAndMode(true);
                PlayerCommandPacket unpacked = default;
                unpacked.Read(packer);

                Assert.AreEqual(cmdId, unpacked.CommandId);
            }
        }

        [Test]
        public void BitPacker_PlayerCommandPacket_MoveAndKickCommands_RoundtripCorrectly()
        {
            var movePacket = new MoveCommand(new Vector2(-0.6f, 0.8f), true).ToPacket();
            using var packer = BitPackerPool.Get();
            Packer<PlayerCommandPacket>.Write(packer, movePacket);
            Assert.LessOrEqual(packer.positionInBytes, 4);

            packer.ResetPositionAndMode(true);
            PlayerCommandPacket unpackedMove = default;
            Packer<PlayerCommandPacket>.Read(packer, ref unpackedMove);

            Assert.AreEqual(PlayerCommandType.Move, unpackedMove.CommandId);
            Assert.IsTrue(unpackedMove.BoolData);
            Assert.AreEqual(-0.6f, unpackedMove.VectorData.x, 0.02f);
            Assert.AreEqual(0.8f, unpackedMove.VectorData.y, 0.02f);

            var kickPacket = new KickCommand(0.65f).ToPacket();
            packer.ResetPositionAndMode(false);
            Packer<PlayerCommandPacket>.Write(packer, kickPacket);
            Assert.AreEqual(2, packer.positionInBytes);

            packer.ResetPositionAndMode(true);
            PlayerCommandPacket unpackedKick = default;
            Packer<PlayerCommandPacket>.Read(packer, ref unpackedKick);

            Assert.AreEqual(PlayerCommandType.Kick, unpackedKick.CommandId);
            Assert.AreEqual(0.65f, unpackedKick.FloatData, 0.01f);
        }

        [Test]
        public void BitPacker_CoreEnums_PackInSingleByteAndRoundtripAllValues()
        {
            AssertEnumRoundtrip<RoomState>();
            AssertEnumRoundtrip<PlayerRole>();
            AssertEnumRoundtrip<GameState>();
            AssertEnumRoundtrip<DeathCause>();
            AssertEnumRoundtrip<AudioCue>();
            AssertEnumRoundtrip<MusicTrack>();
        }

        [Test]
        public void BitPacker_NetworkPayloads_AudioAndLobbyAndEvents_CompressWithinBudget()
        {
            using var packer = BitPackerPool.Get();

            // 1. NetworkAudioPayload default mix: 5 bits cue + 48 bits pos + 1 bit defaultMix = 54 bits -> 7 bytes
            var defaultAudio = new NetworkAudioPayload(AudioCue.Dock, new Vector3(12.34f, -4.56f, 88.12f), 1f, 1f);
            defaultAudio.Write(packer);
            Assert.LessOrEqual(packer.positionInBytes, 7, $"Expected default NetworkAudioPayload <= 7 bytes, got {packer.positionInBytes} bytes.");

            packer.ResetPositionAndMode(true);
            NetworkAudioPayload unpackedAudio = default;
            unpackedAudio.Read(packer);
            Assert.AreEqual(AudioCue.Dock, unpackedAudio.Cue);
            Assert.AreEqual(12.34f, unpackedAudio.Position.x, 0.02f);
            Assert.AreEqual(-4.56f, unpackedAudio.Position.y, 0.02f);
            Assert.AreEqual(88.12f, unpackedAudio.Position.z, 0.02f);
            Assert.AreEqual(1f, unpackedAudio.Volume, 0.001f);
            Assert.AreEqual(1f, unpackedAudio.Pitch, 0.001f);

            // 2. LobbyStatePacket: 2 players + room index <= 4 bytes
            packer.ResetPositionAndMode(false);
            var lobby = new LobbyStatePacket(legsPlayerId: 1, legsReady: true, torsoPlayerId: 2, torsoReady: false, selectedRoomIndex: 5);
            lobby.Write(packer);
            Assert.LessOrEqual(packer.positionInBytes, 4, $"Expected LobbyStatePacket <= 4 bytes, got {packer.positionInBytes} bytes.");

            packer.ResetPositionAndMode(true);
            LobbyStatePacket unpackedLobby = default;
            unpackedLobby.Read(packer);
            Assert.AreEqual(1, unpackedLobby.LegsPlayerId);
            Assert.IsTrue(unpackedLobby.LegsReady);
            Assert.AreEqual(2, unpackedLobby.TorsoPlayerId);
            Assert.IsFalse(unpackedLobby.TorsoReady);
            Assert.AreEqual(5, unpackedLobby.SelectedRoomIndex);

            // 3. KickImpactPayload: 6B pos + 2B octahedral dir + 2B force = 10 bytes (vs 28 bytes raw)
            packer.ResetPositionAndMode(false);
            Vector3 impactDir = new Vector3(0.4f, 0.6f, -0.7f).normalized;
            var impact = new KickImpactPayload(new Vector3(-3.2f, 1.1f, 7.8f), impactDir, 24.5f);
            impact.Write(packer);
            Assert.AreEqual(10, packer.positionInBytes);

            packer.ResetPositionAndMode(true);
            KickImpactPayload unpackedImpact = default;
            unpackedImpact.Read(packer);
            Assert.AreEqual(-3.2f, unpackedImpact.HitPoint.x, 0.02f);
            Assert.Less(Vector3.Angle(impactDir, unpackedImpact.Direction), 2.0f);
            Assert.AreEqual(24.5f, unpackedImpact.KickForce, 0.05f);

            // 4. RoomCompletedEvent: 6 bits room + 16 bits deciseconds = 22 bits -> 3 bytes
            packer.ResetPositionAndMode(false);
            var roomEvt = new RoomCompletedEvent(3, 42.7f);
            roomEvt.Write(packer);
            Assert.AreEqual(3, packer.positionInBytes);

            packer.ResetPositionAndMode(true);
            RoomCompletedEvent unpackedRoom = default;
            unpackedRoom.Read(packer);
            Assert.AreEqual(3, unpackedRoom.RoomIndex);
            Assert.AreEqual(42.7f, unpackedRoom.Duration, 0.1f);
        }

        private static void AssertEnumRoundtrip<TEnum>() where TEnum : struct, Enum
        {
            using var packer = BitPackerPool.Get();
            foreach (TEnum value in Enum.GetValues(typeof(TEnum)))
            {
                packer.ResetPositionAndMode(false);
                Packer<TEnum>.Write(packer, value);
                Assert.AreEqual(1, packer.positionInBytes, $"{typeof(TEnum).Name}.{value} must fit in 3 bits (1 byte).");

                packer.ResetPositionAndMode(true);
                TEnum unpacked = default;
                Packer<TEnum>.Read(packer, ref unpacked);
                Assert.AreEqual(value, unpacked);
            }
        }

        #endregion

        #region 2. GameEventBus Idempotency & Lifecycle Tests

        [Test]
        public void GameEventBus_DuplicateSubscription_InvokesHandlerOnlyOnce()
        {
            var bus = new GameEventBus();
            int callCount = 0;
            Action<RoomCompletedEvent> handler = _ => callCount++;

            // Intentionally subscribe twice (simulating Construct + OnEnable bug)
            bus.Subscribe(handler);
            bus.Subscribe(handler);

            bus.Publish(new RoomCompletedEvent(1, 12.5f));
            Assert.AreEqual(1, callCount, "Duplicate subscription of the same delegate must be deduplicated.");

            // Single unsubscribe must cleanly remove the handler
            bus.Unsubscribe(handler);
            bus.Publish(new RoomCompletedEvent(1, 15f));
            Assert.AreEqual(1, callCount, "Unsubscribe must leave zero dangling invocations.");
        }

        [Test]
        public void GameEventBus_Clear_RemovesAllSubscribers()
        {
            var bus = new GameEventBus();
            bool invoked = false;
            bus.Subscribe<RobotFusedEvent>(_ => invoked = true);

            bus.Clear();
            bus.Publish(new RobotFusedEvent(Vector3.zero));

            Assert.IsFalse(invoked);
        }

        #endregion

        #region 3. Localization & Settings Service Tests

        [Test]
        public void LocalizationService_SwitchesLanguages_AndFallsBackToKeyWhenUnknown()
        {
            var initialLang = LocalizationService.CurrentLanguage;
            try
            {
                LocalizationService.SetLanguage(AppLanguage.Spanish);
                Assert.AreEqual("MODO LOCAL", LocalizationService.Get("LocalPlay"));

                LocalizationService.SetLanguage(AppLanguage.English);
                Assert.AreEqual("LOCAL PLAY", LocalizationService.Get("LocalPlay"));

                Assert.AreEqual("UNKNOWN_KEY_XYZ", LocalizationService.Get("UNKNOWN_KEY_XYZ"));
            }
            finally
            {
                LocalizationService.SetLanguage(initialLang);
            }
        }

        private int _settingsChangeCount;

        private void HandleSettingsChanged()
        {
            _settingsChangeCount++;
        }

        [Test]
        public void SettingsService_VolumeClamping_AndResetDefaults_FiresNotification()
        {
            string[] floatKeys =
            {
                SettingsService.KeyMasterVol,
                SettingsService.KeySfxVol,
                SettingsService.KeyMusicVol,
                SettingsService.KeyAimSens
            };
            string[] intKeys =
            {
                SettingsService.KeyFullscreen,
                SettingsService.KeyVSync,
                SettingsService.KeyResWidth,
                SettingsService.KeyResHeight,
                SettingsService.KeyRefreshRate,
                SettingsService.KeyQualityLevel,
                SettingsService.KeyTargetFps,
                SettingsService.KeyInvertY,
                SettingsService.KeyMuteBg,
                SettingsService.KeyLanguage
            };

            var savedFloats = new Dictionary<string, (bool exists, float val)>();
            var savedInts = new Dictionary<string, (bool exists, int val)>();
            foreach (string key in floatKeys)
            {
                bool exists = PlayerPrefs.HasKey(key);
                savedFloats[key] = (exists, exists ? PlayerPrefs.GetFloat(key) : 0f);
            }
            foreach (string key in intKeys)
            {
                bool exists = PlayerPrefs.HasKey(key);
                savedInts[key] = (exists, exists ? PlayerPrefs.GetInt(key) : 0);
            }
            bool hadOverrides = PlayerPrefs.HasKey(SettingsService.KeyInputOverrides);
            string savedOverrides = hadOverrides ? PlayerPrefs.GetString(SettingsService.KeyInputOverrides) : string.Empty;
            var initialLang = LocalizationService.CurrentLanguage;

            var settings = new SettingsService();
            _settingsChangeCount = 0;
            settings.OnSettingsChanged += HandleSettingsChanged;

            try
            {
                settings.SetMasterVolume(1.5f);
                Assert.AreEqual(1.0f, settings.MasterVolume, 0.001f);

                settings.SetSfxVolume(-0.5f);
                Assert.AreEqual(0.0f, settings.SfxVolume, 0.001f);

                settings.SetInvertYAxis(true);
                Assert.IsTrue(settings.InvertYAxis);

                settings.SetMuteInBackground(true);
                Assert.IsTrue(settings.MuteInBackground);
                Assert.IsTrue(Application.runInBackground, "MuteInBackground must never disable Application.runInBackground in online games.");

                settings.ResetDefaults();
                Assert.AreEqual(1.0f, settings.MasterVolume, 0.001f);
                Assert.AreEqual(1.0f, settings.SfxVolume, 0.001f);
                Assert.IsFalse(settings.InvertYAxis);
                Assert.IsTrue(Application.runInBackground);
                Assert.GreaterOrEqual(_settingsChangeCount, 5);
            }
            finally
            {
                settings.OnSettingsChanged -= HandleSettingsChanged;
                settings.Dispose();

                foreach (var kvp in savedFloats)
                {
                    if (kvp.Value.exists) PlayerPrefs.SetFloat(kvp.Key, kvp.Value.val);
                    else PlayerPrefs.DeleteKey(kvp.Key);
                }
                foreach (var kvp in savedInts)
                {
                    if (kvp.Value.exists) PlayerPrefs.SetInt(kvp.Key, kvp.Value.val);
                    else PlayerPrefs.DeleteKey(kvp.Key);
                }
                if (hadOverrides) PlayerPrefs.SetString(SettingsService.KeyInputOverrides, savedOverrides);
                else PlayerPrefs.DeleteKey(SettingsService.KeyInputOverrides);
                PlayerPrefs.Save();

                LocalizationService.SetLanguage(initialLang);
            }
        }

        #endregion
    }
}
