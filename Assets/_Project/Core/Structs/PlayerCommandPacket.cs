using Game.Core.Commands;
using Game.Core.Packing;
using PurrNet.Packing;
using UnityEngine;

namespace Game.Core.Structs
{
    public struct PlayerCommandPacket : IPacked
    {
        public byte CommandId;
        public Vector2 VectorData;
        public float FloatData;
        public int IntData;
        public bool BoolData;

        public PlayerCommandPacket(byte commandId, Vector2 vectorData = default, float floatData = 0f, int intData = 0, bool boolData = false)
        {
            CommandId = commandId;
            VectorData = vectorData;
            FloatData = floatData;
            IntData = intData;
            BoolData = boolData;
        }

        public void Write(BitPacker packer)
        {
            packer.WriteBits(CommandId, 8);

            switch (CommandId)
            {
                case PlayerCommandType.Move:
                    QuantizedPacking.WriteUnitVector2(VectorData, packer);
                    packer.WriteBit(BoolData);
                    break;

                case PlayerCommandType.Climb:
                    QuantizedPacking.WriteUnitVector2(VectorData, packer);
                    break;

                case PlayerCommandType.Kick:
                    QuantizedPacking.WriteNormalizedByte(FloatData, packer);
                    break;

                case PlayerCommandType.Magnet:
                    packer.WriteBit(BoolData);
                    break;

                case PlayerCommandType.Jump:
                case PlayerCommandType.Grab:
                case PlayerCommandType.Throw:
                case PlayerCommandType.Interact:
                case PlayerCommandType.Fuse:
                case PlayerCommandType.Separate:
                    break;

                default:
                    bool hasVec = VectorData.sqrMagnitude > 0.0001f;
                    bool hasFloat = Mathf.Abs(FloatData) > 0.0001f;
                    bool hasInt = IntData != 0;
                    packer.WriteBit(hasVec);
                    packer.WriteBit(hasFloat);
                    packer.WriteBit(hasInt);
                    packer.WriteBit(BoolData);

                    if (hasVec)
                    {
                        Packer<float>.Write(packer, VectorData.x);
                        Packer<float>.Write(packer, VectorData.y);
                    }
                    if (hasFloat)
                    {
                        Packer<float>.Write(packer, FloatData);
                    }
                    if (hasInt)
                    {
                        PackIntegers.Write(packer, IntData);
                    }
                    break;
            }
        }

        public void Read(BitPacker packer)
        {
            CommandId = (byte)packer.ReadBits(8);
            VectorData = Vector2.zero;
            FloatData = 0f;
            IntData = 0;
            BoolData = false;

            switch (CommandId)
            {
                case PlayerCommandType.Move:
                    QuantizedPacking.ReadUnitVector2(out VectorData, packer);
                    BoolData = packer.ReadBit();
                    break;

                case PlayerCommandType.Climb:
                    QuantizedPacking.ReadUnitVector2(out VectorData, packer);
                    break;

                case PlayerCommandType.Kick:
                    QuantizedPacking.ReadNormalizedByte(out FloatData, packer);
                    break;

                case PlayerCommandType.Magnet:
                    BoolData = packer.ReadBit();
                    break;

                case PlayerCommandType.Jump:
                case PlayerCommandType.Grab:
                case PlayerCommandType.Throw:
                case PlayerCommandType.Interact:
                case PlayerCommandType.Fuse:
                case PlayerCommandType.Separate:
                    break;

                default:
                    bool hasVec = packer.ReadBit();
                    bool hasFloat = packer.ReadBit();
                    bool hasInt = packer.ReadBit();
                    BoolData = packer.ReadBit();

                    if (hasVec)
                    {
                        float vx = 0f;
                        float vy = 0f;
                        Packer<float>.Read(packer, ref vx);
                        Packer<float>.Read(packer, ref vy);
                        VectorData = new Vector2(vx, vy);
                    }
                    if (hasFloat)
                    {
                        Packer<float>.Read(packer, ref FloatData);
                    }
                    if (hasInt)
                    {
                        PackIntegers.Read(packer, ref IntData);
                    }
                    break;
            }
        }
    }
}
