using PurrNet.Packing;
using UnityEngine;

namespace Game.Core.Packing
{
    public static class QuantizedPacking
    {
        private const float TwoPi = Mathf.PI * 2f;
        private const float PositionScale = 50f;
        private const float InvPositionScale = 0.02f;
        private const float MaxPositionAbs = 655.34f;

        public static void WriteUnitVector2(in Vector2 value, BitPacker packer)
        {
            float sqrMag = value.sqrMagnitude;
            if (sqrMag < 0.0001f)
            {
                packer.WriteBit(false);
                return;
            }

            Vector2 v = sqrMag > 1f ? value / Mathf.Sqrt(sqrMag) : value;
            packer.WriteBit(true);
            byte qx = (byte)Mathf.RoundToInt((Mathf.Clamp(v.x, -1f, 1f) + 1f) * 127f);
            byte qy = (byte)Mathf.RoundToInt((Mathf.Clamp(v.y, -1f, 1f) + 1f) * 127f);
            packer.WriteBits(qx, 8);
            packer.WriteBits(qy, 8);
        }

        public static void ReadUnitVector2(out Vector2 value, BitPacker packer)
        {
            if (!packer.ReadBit())
            {
                value = Vector2.zero;
                return;
            }

            byte qx = (byte)packer.ReadBits(8);
            byte qy = (byte)packer.ReadBits(8);
            float x = (qx / 127f) - 1f;
            float y = (qy / 127f) - 1f;
            if (Mathf.Abs(x) < 0.01f) x = 0f;
            if (Mathf.Abs(y) < 0.01f) y = 0f;
            value = new Vector2(x, y);
        }

        public static void WriteDirectionAngle2D(in Vector2 dir, BitPacker packer)
        {
            if (dir.sqrMagnitude < 0.0001f)
            {
                packer.WriteBit(false);
                return;
            }

            packer.WriteBit(true);
            float angle = Mathf.Atan2(dir.y, dir.x);
            float normalized = Mathf.Repeat(angle / TwoPi, 1f);
            byte quantized = (byte)(Mathf.RoundToInt(normalized * 256f) & 0xFF);
            packer.WriteBits(quantized, 8);
        }

        public static void ReadDirectionAngle2D(out Vector2 dir, BitPacker packer)
        {
            if (!packer.ReadBit())
            {
                dir = Vector2.zero;
                return;
            }

            byte quantized = (byte)packer.ReadBits(8);
            float angle = (quantized / 256f) * TwoPi;
            float x = Mathf.Cos(angle);
            float y = Mathf.Sin(angle);
            if (Mathf.Abs(x) < 0.0005f) x = 0f;
            if (Mathf.Abs(y) < 0.0005f) y = 0f;
            dir = new Vector2(x, y);
        }

        public static void WriteNormalizedByte(float value, BitPacker packer)
        {
            byte q = (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
            packer.WriteBits(q, 8);
        }

        public static void ReadNormalizedByte(out float value, BitPacker packer)
        {
            byte q = (byte)packer.ReadBits(8);
            value = q / 255f;
        }

        public static void WriteQuantizedPosition(in Vector3 position, BitPacker packer)
        {
            short qx = (short)Mathf.RoundToInt(Mathf.Clamp(position.x, -MaxPositionAbs, MaxPositionAbs) * PositionScale);
            short qy = (short)Mathf.RoundToInt(Mathf.Clamp(position.y, -MaxPositionAbs, MaxPositionAbs) * PositionScale);
            short qz = (short)Mathf.RoundToInt(Mathf.Clamp(position.z, -MaxPositionAbs, MaxPositionAbs) * PositionScale);

            packer.WriteBits((ushort)qx, 16);
            packer.WriteBits((ushort)qy, 16);
            packer.WriteBits((ushort)qz, 16);
        }

        public static void ReadQuantizedPosition(out Vector3 position, BitPacker packer)
        {
            short qx = (short)(ushort)packer.ReadBits(16);
            short qy = (short)(ushort)packer.ReadBits(16);
            short qz = (short)(ushort)packer.ReadBits(16);

            position = new Vector3(
                qx * InvPositionScale,
                qy * InvPositionScale,
                qz * InvPositionScale);
        }

        public static void WriteUnitVector3(in Vector3 direction, BitPacker packer)
        {
            float sqrMag = direction.sqrMagnitude;
            if (sqrMag < 0.0001f)
            {
                packer.WriteBits(0x80UL, 8);
                packer.WriteBits(0x80UL, 8);
                return;
            }

            Vector3 n = direction / Mathf.Sqrt(sqrMag);
            float invL1 = 1f / (Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z));
            float ox = n.x * invL1;
            float oy = n.y * invL1;

            if (n.z < 0f)
            {
                float signX = ox >= 0f ? 1f : -1f;
                float signY = oy >= 0f ? 1f : -1f;
                float foldedX = (1f - Mathf.Abs(oy)) * signX;
                float foldedY = (1f - Mathf.Abs(ox)) * signY;
                ox = foldedX;
                oy = foldedY;
            }

            sbyte qx = (sbyte)Mathf.Clamp(Mathf.RoundToInt(ox * 127f), -127, 127);
            sbyte qy = (sbyte)Mathf.Clamp(Mathf.RoundToInt(oy * 127f), -127, 127);
            packer.WriteBits((byte)qx, 8);
            packer.WriteBits((byte)qy, 8);
        }

        public static void ReadUnitVector3(out Vector3 direction, BitPacker packer)
        {
            sbyte qx = (sbyte)(byte)packer.ReadBits(8);
            sbyte qy = (sbyte)(byte)packer.ReadBits(8);

            if (qx == sbyte.MinValue && qy == sbyte.MinValue)
            {
                direction = Vector3.zero;
                return;
            }

            float ox = qx / 127f;
            float oy = qy / 127f;
            float oz = 1f - Mathf.Abs(ox) - Mathf.Abs(oy);

            if (oz < 0f)
            {
                float signX = ox >= 0f ? 1f : -1f;
                float signY = oy >= 0f ? 1f : -1f;
                float unfoldedX = (1f - Mathf.Abs(oy)) * signX;
                float unfoldedY = (1f - Mathf.Abs(ox)) * signY;
                ox = unfoldedX;
                oy = unfoldedY;
            }

            Vector3 raw = new Vector3(ox, oy, oz);
            float mag = raw.magnitude;
            direction = mag > 0.0001f ? raw / mag : Vector3.forward;
        }

        public static void WriteYawRotation(in Quaternion rotation, BitPacker packer)
        {
            float yaw = Mathf.Repeat(rotation.eulerAngles.y, 360f);
            ushort qYaw = (ushort)(Mathf.RoundToInt((yaw / 360f) * 65536f) & 0xFFFF);
            packer.WriteBits(qYaw, 16);
        }

        public static void ReadYawRotation(out Quaternion rotation, BitPacker packer)
        {
            ushort qYaw = (ushort)packer.ReadBits(16);
            float yaw = (qYaw / 65536f) * 360f;
            rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
