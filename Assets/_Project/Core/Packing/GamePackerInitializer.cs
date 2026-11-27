using Game.Core.Enums;
using PurrNet.Packing;
using PurrNet.Utils;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game.Core.Packing
{
    public static class GamePackerInitializer
    {
#if UNITY_EDITOR
        [InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Initialize()
        {
            RegisterRoomState();
            RegisterPlayerRole();
            RegisterGameState();
            RegisterDeathCause();
            RegisterAudioCue();
            RegisterMusicTrack();
        }

        private static void RegisterRoomState()
        {
            Hasher.PrepareType(typeof(RoomState));
            Packer<RoomState>.RegisterWriter(WriteRoomState);
            Packer<RoomState>.RegisterReader(ReadRoomState);
        }

        private static void WriteRoomState(BitPacker packer, RoomState value)
        {
            packer.WriteBits((ulong)(int)value, 3);
        }

        private static void ReadRoomState(BitPacker packer, ref RoomState value)
        {
            value = (RoomState)(int)packer.ReadBits(3);
        }

        private static void RegisterPlayerRole()
        {
            Hasher.PrepareType(typeof(PlayerRole));
            Packer<PlayerRole>.RegisterWriter(WritePlayerRole);
            Packer<PlayerRole>.RegisterReader(ReadPlayerRole);
        }

        private static void WritePlayerRole(BitPacker packer, PlayerRole value)
        {
            packer.WriteBits((ulong)(int)value, 3);
        }

        private static void ReadPlayerRole(BitPacker packer, ref PlayerRole value)
        {
            value = (PlayerRole)(int)packer.ReadBits(3);
        }

        private static void RegisterGameState()
        {
            Hasher.PrepareType(typeof(GameState));
            Packer<GameState>.RegisterWriter(WriteGameState);
            Packer<GameState>.RegisterReader(ReadGameState);
        }

        private static void WriteGameState(BitPacker packer, GameState value)
        {
            packer.WriteBits((ulong)(int)value, 3);
        }

        private static void ReadGameState(BitPacker packer, ref GameState value)
        {
            value = (GameState)(int)packer.ReadBits(3);
        }

        private static void RegisterDeathCause()
        {
            Hasher.PrepareType(typeof(DeathCause));
            Packer<DeathCause>.RegisterWriter(WriteDeathCause);
            Packer<DeathCause>.RegisterReader(ReadDeathCause);
        }

        private static void WriteDeathCause(BitPacker packer, DeathCause value)
        {
            packer.WriteBits((ulong)(int)value, 3);
        }

        private static void ReadDeathCause(BitPacker packer, ref DeathCause value)
        {
            value = (DeathCause)(int)packer.ReadBits(3);
        }

        private static void RegisterAudioCue()
        {
            Hasher.PrepareType(typeof(AudioCue));
            Packer<AudioCue>.RegisterWriter(WriteAudioCue);
            Packer<AudioCue>.RegisterReader(ReadAudioCue);
        }

        private static void WriteAudioCue(BitPacker packer, AudioCue value)
        {
            packer.WriteBits((byte)value, 5);
        }

        private static void ReadAudioCue(BitPacker packer, ref AudioCue value)
        {
            value = (AudioCue)(byte)packer.ReadBits(5);
        }

        private static void RegisterMusicTrack()
        {
            Hasher.PrepareType(typeof(MusicTrack));
            Packer<MusicTrack>.RegisterWriter(WriteMusicTrack);
            Packer<MusicTrack>.RegisterReader(ReadMusicTrack);
        }

        private static void WriteMusicTrack(BitPacker packer, MusicTrack value)
        {
            packer.WriteBits((ulong)(int)value, 3);
        }

        private static void ReadMusicTrack(BitPacker packer, ref MusicTrack value)
        {
            value = (MusicTrack)(int)packer.ReadBits(3);
        }
    }
}
