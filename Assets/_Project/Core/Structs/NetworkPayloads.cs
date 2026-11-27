using Game.Core.Enums;
using Game.Core.Packing;
using PurrNet.Packing;
using UnityEngine;

namespace Game.Core.Structs
{
    public struct NetworkAudioPayload : IPacked
    {
        private const float MinPitch = 0.25f;
        private const float MaxPitch = 3.0f;

        public AudioCue Cue;
        public Vector3 Position;
        public float Volume;
        public float Pitch;

        public NetworkAudioPayload(AudioCue cue, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            Cue = cue;
            Position = position;
            Volume = volume;
            Pitch = pitch;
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
                float normalizedPitch = Mathf.InverseLerp(MinPitch, MaxPitch, Pitch);
                QuantizedPacking.WriteNormalizedByte(normalizedPitch, packer);
            }
        }

        public void Read(BitPacker packer)
        {
            Cue = (AudioCue)(byte)packer.ReadBits(5);
            QuantizedPacking.ReadQuantizedPosition(out Position, packer);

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

    public struct LobbyStatePacket : IPacked
    {
        public int LegsPlayerId;
        public bool LegsReady;
        public int TorsoPlayerId;
        public bool TorsoReady;
        public int SelectedRoomIndex;

        public LobbyStatePacket(int legsPlayerId, bool legsReady, int torsoPlayerId, bool torsoReady, int selectedRoomIndex)
        {
            LegsPlayerId = legsPlayerId;
            LegsReady = legsReady;
            TorsoPlayerId = torsoPlayerId;
            TorsoReady = torsoReady;
            SelectedRoomIndex = selectedRoomIndex;
        }

        public void Write(BitPacker packer)
        {
            bool hasLegs = LegsPlayerId >= 0;
            bool hasTorso = TorsoPlayerId >= 0;

            packer.WriteBit(hasLegs);
            packer.WriteBit(hasTorso);
            packer.WriteBit(LegsReady);
            packer.WriteBit(TorsoReady);
            packer.WriteBits((ulong)Mathf.Clamp(SelectedRoomIndex, 0, 63), 6);

            if (hasLegs)
            {
                WriteCompactPlayerId(packer, LegsPlayerId);
            }

            if (hasTorso)
            {
                WriteCompactPlayerId(packer, TorsoPlayerId);
            }
        }

        public void Read(BitPacker packer)
        {
            bool hasLegs = packer.ReadBit();
            bool hasTorso = packer.ReadBit();
            LegsReady = packer.ReadBit();
            TorsoReady = packer.ReadBit();
            SelectedRoomIndex = (int)packer.ReadBits(6);

            LegsPlayerId = hasLegs ? ReadCompactPlayerId(packer) : -1;
            TorsoPlayerId = hasTorso ? ReadCompactPlayerId(packer) : -1;
        }

        private static void WriteCompactPlayerId(BitPacker packer, int playerId)
        {
            if (playerId >= 0 && playerId <= 255)
            {
                packer.WriteBit(true);
                packer.WriteBits((byte)playerId, 8);
            }
            else
            {
                packer.WriteBit(false);
                PackIntegers.Write(packer, playerId);
            }
        }

        private static int ReadCompactPlayerId(BitPacker packer)
        {
            if (packer.ReadBit())
            {
                return (byte)packer.ReadBits(8);
            }

            int fullId = 0;
            PackIntegers.Read(packer, ref fullId);
            return fullId;
        }
    }

    public struct KickEffectPayload : IPacked
    {
        public Vector3 Origin;
        public float ChargeRatio;

        public KickEffectPayload(Vector3 origin, float chargeRatio)
        {
            Origin = origin;
            ChargeRatio = chargeRatio;
        }

        public void Write(BitPacker packer)
        {
            QuantizedPacking.WriteQuantizedPosition(Origin, packer);
            QuantizedPacking.WriteNormalizedByte(ChargeRatio, packer);
        }

        public void Read(BitPacker packer)
        {
            QuantizedPacking.ReadQuantizedPosition(out Origin, packer);
            QuantizedPacking.ReadNormalizedByte(out ChargeRatio, packer);
        }
    }

    public struct QuantizedPositionPayload : IPacked
    {
        public Vector3 Position;

        public QuantizedPositionPayload(Vector3 position)
        {
            Position = position;
        }

        public void Write(BitPacker packer)
        {
            QuantizedPacking.WriteQuantizedPosition(Position, packer);
        }

        public void Read(BitPacker packer)
        {
            QuantizedPacking.ReadQuantizedPosition(out Position, packer);
        }
    }

    public struct KickImpactPayload : IPacked
    {
        private const float MaxKickForce = 128f;

        public Vector3 HitPoint;
        public Vector3 Direction;
        public float KickForce;

        public KickImpactPayload(Vector3 hitPoint, Vector3 direction, float kickForce)
        {
            HitPoint = hitPoint;
            Direction = direction;
            KickForce = kickForce;
        }

        public void Write(BitPacker packer)
        {
            QuantizedPacking.WriteQuantizedPosition(HitPoint, packer);
            QuantizedPacking.WriteUnitVector3(Direction, packer);
            ushort quantizedForce = (ushort)Mathf.RoundToInt((Mathf.Clamp(KickForce, 0f, MaxKickForce) / MaxKickForce) * 65535f);
            packer.WriteBits(quantizedForce, 16);
        }

        public void Read(BitPacker packer)
        {
            QuantizedPacking.ReadQuantizedPosition(out HitPoint, packer);
            QuantizedPacking.ReadUnitVector3(out Direction, packer);
            ushort quantizedForce = (ushort)packer.ReadBits(16);
            KickForce = (quantizedForce / 65535f) * MaxKickForce;
        }
    }
}
