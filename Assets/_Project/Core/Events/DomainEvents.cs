using Game.Core.Enums;
using Game.Core.Packing;
using PurrNet.Packing;
using UnityEngine;

namespace Game.Core.Events
{
    public readonly struct GameStateChangedEvent
    {
        public readonly GameState OldState;
        public readonly GameState NewState;

        public GameStateChangedEvent(GameState oldState, GameState newState)
        {
            OldState = oldState;
            NewState = newState;
        }
    }

    public readonly struct PlayerConnectedEvent
    {
        public readonly int PlayerId;
        public readonly bool IsLocal;

        public PlayerConnectedEvent(int playerId, bool isLocal)
        {
            PlayerId = playerId;
            IsLocal = isLocal;
        }
    }

    public readonly struct PlayerDisconnectedEvent
    {
        public readonly int PlayerId;

        public PlayerDisconnectedEvent(int playerId)
        {
            PlayerId = playerId;
        }
    }

    public readonly struct PlayerRoleChangedEvent
    {
        public readonly int PlayerId;
        public readonly PlayerRole NewRole;

        public PlayerRoleChangedEvent(int playerId, PlayerRole newRole)
        {
            PlayerId = playerId;
            NewRole = newRole;
        }
    }

    public struct PlayerDiedEvent : IPacked
    {
        public int PlayerId;
        public PlayerRole Role;
        public Vector3 Position;
        public DeathCause Cause;

        public PlayerDiedEvent(int playerId, PlayerRole role, Vector3 position, DeathCause cause = DeathCause.Hazard)
        {
            PlayerId = playerId;
            Role = role;
            Position = position;
            Cause = cause;
        }

        public void Write(BitPacker packer)
        {
            PackIntegers.Write(packer, PlayerId);
            packer.WriteBits((ulong)(int)Role, 3);
            packer.WriteBits((ulong)(int)Cause, 3);
            QuantizedPacking.WriteQuantizedPosition(Position, packer);
        }

        public void Read(BitPacker packer)
        {
            PackIntegers.Read(packer, ref PlayerId);
            Role = (PlayerRole)(int)packer.ReadBits(3);
            Cause = (DeathCause)(int)packer.ReadBits(3);
            QuantizedPacking.ReadQuantizedPosition(out Position, packer);
        }
    }

    public struct PlayerRespawnedEvent : IPacked
    {
        public int PlayerId;
        public PlayerRole Role;
        public Vector3 Position;

        public PlayerRespawnedEvent(int playerId, PlayerRole role, Vector3 position)
        {
            PlayerId = playerId;
            Role = role;
            Position = position;
        }

        public void Write(BitPacker packer)
        {
            PackIntegers.Write(packer, PlayerId);
            packer.WriteBits((ulong)(int)Role, 3);
            QuantizedPacking.WriteQuantizedPosition(Position, packer);
        }

        public void Read(BitPacker packer)
        {
            PackIntegers.Read(packer, ref PlayerId);
            Role = (PlayerRole)(int)packer.ReadBits(3);
            QuantizedPacking.ReadQuantizedPosition(out Position, packer);
        }
    }

    public struct RoomCompletedEvent : IPacked
    {
        public int RoomIndex;
        public float Duration;

        public RoomCompletedEvent(int roomIndex, float duration)
        {
            RoomIndex = roomIndex;
            Duration = duration;
        }

        public void Write(BitPacker packer)
        {
            packer.WriteBits((ulong)Mathf.Clamp(RoomIndex, 0, 63), 6);
            uint quantizedDeciseconds = (uint)Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, Duration) * 10f), 0, 65535);
            packer.WriteBits(quantizedDeciseconds, 16);
        }

        public void Read(BitPacker packer)
        {
            RoomIndex = (int)packer.ReadBits(6);
            ushort quantizedDeciseconds = (ushort)packer.ReadBits(16);
            Duration = quantizedDeciseconds * 0.1f;
        }
    }

    public struct RobotFusedEvent : IPacked
    {
        public Vector3 FusionPosition;

        public RobotFusedEvent(Vector3 fusionPosition)
        {
            FusionPosition = fusionPosition;
        }

        public void Write(BitPacker packer)
        {
            QuantizedPacking.WriteQuantizedPosition(FusionPosition, packer);
        }

        public void Read(BitPacker packer)
        {
            QuantizedPacking.ReadQuantizedPosition(out FusionPosition, packer);
        }
    }

    public struct RobotSeparatedEvent : IPacked
    {
        public Vector3 SeparationPosition;

        public RobotSeparatedEvent(Vector3 separationPosition)
        {
            SeparationPosition = separationPosition;
        }

        public void Write(BitPacker packer)
        {
            QuantizedPacking.WriteQuantizedPosition(SeparationPosition, packer);
        }

        public void Read(BitPacker packer)
        {
            QuantizedPacking.ReadQuantizedPosition(out SeparationPosition, packer);
        }
    }

    public struct AudioCueEvent : IPacked
    {
        private const float MinPitch = 0.25f;
        private const float MaxPitch = 3.0f;

        public AudioCue Cue;
        public Vector3 Position;
        public float Volume;
        public float Pitch;
        public bool LocalOnly;

        public AudioCueEvent(AudioCue cue, Vector3 position, float volume = 1f, float pitch = 1f, bool localOnly = false)
        {
            Cue = cue;
            Position = position;
            Volume = volume;
            Pitch = pitch;
            LocalOnly = localOnly;
        }

        public void Write(BitPacker packer)
        {
            packer.WriteBits((byte)Cue, 5);
            QuantizedPacking.WriteQuantizedPosition(Position, packer);

            bool isDefaultMix = Mathf.Abs(Volume - 1f) < 0.005f && Mathf.Abs(Pitch - 1f) < 0.005f;
            packer.WriteBit(isDefaultMix);
            if (!isDefaultMix)
            {
                QuantizedPacking.WriteNormalizedByte(Volume, packer);
                QuantizedPacking.WriteNormalizedByte(Mathf.InverseLerp(MinPitch, MaxPitch, Pitch), packer);
            }
        }

        public void Read(BitPacker packer)
        {
            Cue = (AudioCue)(byte)packer.ReadBits(5);
            QuantizedPacking.ReadQuantizedPosition(out Position, packer);
            LocalOnly = false;

            if (packer.ReadBit())
            {
                Volume = 1f;
                Pitch = 1f;
            }
            else
            {
                QuantizedPacking.ReadNormalizedByte(out Volume, packer);
                QuantizedPacking.ReadNormalizedByte(out float normalizedPitch, packer);
                Pitch = Mathf.Lerp(MinPitch, MaxPitch, normalizedPitch);
            }
        }
    }

    public readonly struct PlayerLobbyStateChangedEvent
    {
        public readonly int PlayerId;
        public readonly PlayerRole Role;
        public readonly bool IsReady;

        public PlayerLobbyStateChangedEvent(int playerId, PlayerRole role, bool isReady)
        {
            PlayerId = playerId;
            Role = role;
            IsReady = isReady;
        }
    }

    public readonly struct CatapultLaunchedEvent
    {
        public readonly Vector3 Impulse;
        public readonly float TensionRatio;

        public CatapultLaunchedEvent(Vector3 impulse, float tensionRatio)
        {
            Impulse = impulse;
            TensionRatio = tensionRatio;
        }
    }

    public readonly struct HeavyDoorProgressChangedEvent
    {
        public readonly int DoorId;
        public readonly float Progress;
        public readonly bool IsFullyOpened;

        public HeavyDoorProgressChangedEvent(int doorId, float progress, bool isFullyOpened)
        {
            DoorId = doorId;
            Progress = progress;
            IsFullyOpened = isFullyOpened;
        }
    }

    public readonly struct LegsMagneticSurfaceChangedEvent
    {
        public readonly bool IsAttached;
        public readonly Vector3 SurfaceNormal;
        public readonly Vector3 ContactPoint;

        public LegsMagneticSurfaceChangedEvent(bool isAttached, Vector3 surfaceNormal, Vector3 contactPoint)
        {
            IsAttached = isAttached;
            SurfaceNormal = surfaceNormal;
            ContactPoint = contactPoint;
        }
    }
}
