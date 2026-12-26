using System;
using System.Buffers.Binary;
using Pose = ControllerFusion.Samples.ChallengeGhost.Pose;

namespace ControllerFusion.Samples
{
    public static class ChallengeGhostCodec
    {
        private const uint MagicVersion = 0x01304743;
        private const int Header = 20;
        private const int Stride = 20;
        private const int MaxBytes = Header + ChallengeRecord.MaxIdBytes + Stride * ChallengeGhost.MaxFrames + 4;

        private static uint Crc(ReadOnlySpan<byte> bytes)
        {
            uint crc = uint.MaxValue;
            foreach (byte b in bytes)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                    crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
            }
            return ~crc;
        }

        private static void Write(Span<byte> bytes, double value) =>
            BinaryPrimitives.WriteInt32LittleEndian(bytes, BitConverter.SingleToInt32Bits((float)value));

        private static float Read(ReadOnlySpan<byte> bytes) =>
            BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes));

        public static byte[] Encode(ChallengeGhost ghost)
        {
            if (ghost == null) throw new ArgumentNullException(nameof(ghost));
            byte[] id = ChallengeRecord.Utf8.GetBytes(ghost.CourseId);
            var data = new byte[Header + id.Length + Stride * ghost.FrameCount + 4];
            BinaryPrimitives.WriteUInt32LittleEndian(data, MagicVersion);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), ghost.CourseRevision);
            BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(8), BitConverter.DoubleToInt64Bits(ghost.TotalSeconds));
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(16), (ushort)id.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(18), (ushort)ghost.FrameCount);
            id.CopyTo(data, Header);
            var rest = data.AsSpan(Header + id.Length);
            for (int i = 0; i < ghost.FrameCount; i++)
            {
                var pose = ghost.Frame(i);
                Write(rest, pose.X);
                Write(rest.Slice(4), pose.Y);
                Write(rest.Slice(8), pose.Z);
                BinaryPrimitives.WriteInt64LittleEndian(rest.Slice(12), BitConverter.DoubleToInt64Bits(pose.Yaw));
                rest = rest.Slice(Stride);
            }
            BinaryPrimitives.WriteUInt32LittleEndian(rest, Crc(data.AsSpan(0, data.Length - 4)));
            return data;
        }

        public static bool TryDecode(byte[] data, ChallengeRecord record, out ChallengeGhost ghost)
        {
            ghost = null;
            if (data == null || record == null || data.Length < Header + 4 || data.Length > MaxBytes ||
                record.TotalSeconds > ChallengeGhost.MaxSeconds) return false;

            int size = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(16));
            int count = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(18));
            double time = record.TotalSeconds;
            int tick = ChallengeGhost.Tick(time);
            int expected = tick + (tick / (double)ChallengeGhost.Rate == time ? 1 : 2);
            if (BinaryPrimitives.ReadUInt32LittleEndian(data) != MagicVersion ||
                BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(4)) != record.CourseRevision ||
                BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(8))) != time ||
                size > ChallengeRecord.MaxIdBytes || count != expected || count > ChallengeGhost.MaxFrames ||
                data.Length != Header + size + Stride * count + 4 ||
                !data.AsSpan(Header, size).SequenceEqual(ChallengeRecord.Utf8.GetBytes(record.CourseId)) ||
                BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(data.Length - 4)) !=
                    Crc(data.AsSpan(0, data.Length - 4))) return false;

            var poses = new Pose[count];
            var rest = data.AsSpan(Header + size);
            for (int i = 0; i < count; i++)
            {
                float x = Read(rest), y = Read(rest.Slice(4)), z = Read(rest.Slice(8));
                double yaw = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(rest.Slice(12)));
                if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) ||
                    !(yaw >= 0 && yaw < 360)) return false;
                poses[i] = new Pose(x, y, z, yaw);
                rest = rest.Slice(Stride);
            }
            ghost = new ChallengeGhost(record, poses);
            return true;
        }
    }
}
