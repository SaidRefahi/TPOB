using Game.Core.Packing;
using PurrNet.Packing;
using UnityEngine;

namespace Game.Core.Structs
{
    public struct TorsoInputData : IPacked
    {
        public Vector2 MoveDirection;
        public Vector2 AimDirection;
        public bool GrabTriggered;
        public bool ThrowTriggered;
        public bool MagnetHeld;
        public bool InteractTriggered;
        public byte Sequence;

        public bool HasDiscreteActions => GrabTriggered || ThrowTriggered || InteractTriggered;

        public TorsoInputData(
            Vector2 moveDirection,
            Vector2 aimDirection,
            bool grabTriggered,
            bool throwTriggered,
            bool magnetHeld,
            bool interactTriggered,
            byte sequence = 0)
        {
            MoveDirection = moveDirection;
            AimDirection = aimDirection;
            GrabTriggered = grabTriggered;
            ThrowTriggered = throwTriggered;
            MagnetHeld = magnetHeld;
            InteractTriggered = interactTriggered;
            Sequence = sequence;
        }

        public void Write(BitPacker packer)
        {
            packer.WriteBits(Sequence, 8);
            packer.WriteBit(GrabTriggered);
            packer.WriteBit(ThrowTriggered);
            packer.WriteBit(MagnetHeld);
            packer.WriteBit(InteractTriggered);
            QuantizedPacking.WriteUnitVector2(MoveDirection, packer);
            QuantizedPacking.WriteDirectionAngle2D(AimDirection, packer);
        }

        public void Read(BitPacker packer)
        {
            Sequence = (byte)packer.ReadBits(8);
            GrabTriggered = packer.ReadBit();
            ThrowTriggered = packer.ReadBit();
            MagnetHeld = packer.ReadBit();
            InteractTriggered = packer.ReadBit();
            QuantizedPacking.ReadUnitVector2(out MoveDirection, packer);
            QuantizedPacking.ReadDirectionAngle2D(out AimDirection, packer);
        }
    }
}
