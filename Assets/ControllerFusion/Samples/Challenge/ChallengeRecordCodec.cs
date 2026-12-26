using System;
using System.IO;

namespace ControllerFusion.Samples
{
    public static class ChallengeRecordCodec
    {
        // Little-endian Int32 version, ID byte count, revision, retries, point count,
        // followed by strict UTF-8 ID bytes and cumulative IEEE 754 binary64 seconds.
        private const int Version = 1;
        private const int HeaderSize = 5 * sizeof(int);
        private const int MaxSize = HeaderSize + ChallengeRecord.MaxIdBytes + ChallengeRecord.MaxPoints * sizeof(double);

        public static byte[] Encode(ChallengeRecord record)
        {
            if (record == null)
                throw new ArgumentNullException(nameof(record));

            byte[] id = ChallengeRecord.Utf8.GetBytes(record.CourseId);
            int count = record.CumulativeSeconds.Count;
            var data = new byte[HeaderSize + id.Length + count * sizeof(double)];
            using var writer = new BinaryWriter(new MemoryStream(data));
            writer.Write(Version);
            writer.Write(id.Length);
            writer.Write(record.CourseRevision);
            writer.Write(record.RetryCount);
            writer.Write(count);
            writer.Write(id);
            for (int i = 0; i < count; i++)
                writer.Write(record.CumulativeSeconds[i]);
            return data;
        }

        public static bool TryDecode(byte[] data, string courseId, int courseRevision, int checkpointCount,
            out ChallengeRecord record)
        {
            record = null;
            if (data == null || data.Length < HeaderSize || data.Length > MaxSize)
                return false;

            using var reader = new BinaryReader(new MemoryStream(data, false));
            if (reader.ReadInt32() != Version)
                return false;
            int length = reader.ReadInt32();
            int revision = reader.ReadInt32();
            int retries = reader.ReadInt32();
            int count = reader.ReadInt32();
            if (length <= 0 || length > ChallengeRecord.MaxIdBytes || revision < 0 || revision != courseRevision ||
                retries < 0 || count <= 0 || count > ChallengeRecord.MaxPoints || count - 1 != checkpointCount ||
                data.Length != HeaderSize + length + count * sizeof(double))
                return false;

            try
            {
                if (ChallengeRecord.Utf8.GetString(reader.ReadBytes(length)) != courseId)
                    return false;
                var times = new double[count];
                for (int i = 0; i < count; i++)
                    times[i] = reader.ReadDouble();
                record = new ChallengeRecord(courseId, revision, retries, times);
                return true;
            }
            catch (ArgumentException)
            {
                // Invalid UTF-8 or record invariants.
                return false;
            }
        }
    }
}
