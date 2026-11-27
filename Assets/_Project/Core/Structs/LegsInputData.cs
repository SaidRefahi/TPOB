using Game.Core.Packing;
using PurrNet.Packing;
using UnityEngine;

namespace Game.Core.Structs
{
    public struct LegsInputData : IPacked
    {
        public Vector2 MoveDirection;
        public bool JumpTriggered;
        public bool KickTriggered;
        public bool SprintHeld;
        public float KickCharge;
        public byte Sequence;

        public bool HasDiscreteActions => JumpTriggered || KickTriggered;

        public LegsInputData(
            Vector2 moveDirection,
            bool jumpTriggered,
            bool kickTriggered,
            bool sprintHeld,
            float kickCharge = 0f,
            byte sequence = 0)
        {
            MoveDirection = moveDirection;
            JumpTriggered = jumpTriggered;
            KickTriggered = kickTriggered;
            SprintHeld = sprintHeld;
            KickCharge = kickCharge;
            Sequence = sequence;
        }

        public void Write(BitPacker packer)
        {
            packer.WriteBits(Sequence, 8);
            packer.WriteBit(JumpTriggered);
            packer.WriteBit(KickTriggered);
            packer.WriteBit(SprintHeld);
            QuantizedPacking.WriteUnitVector2(MoveDirection, packer);

            if (KickTriggered)
            {
                QuantizedPacking.WriteNormalizedByte(KickCharge, packer);
            }
        }

        public void Read(BitPacker packer)
        {
            Sequence = (byte)packer.ReadBits(8);
            JumpTriggered = packer.ReadBit();
            KickTriggered = packer.ReadBit();
            SprintHeld = packer.ReadBit();
            QuantizedPacking.ReadUnitVector2(out MoveDirection, packer);

            if (KickTriggered)
            {
                QuantizedPacking.ReadNormalizedByte(out KickCharge, packer);
            }
            else
            {
                KickCharge = 0f;
            }
        }
    }
}
