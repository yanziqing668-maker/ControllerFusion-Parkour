using System;
using System.IO;
using System.Security.Cryptography;

namespace ControllerFusion.Samples
{
    public static class SprintTrialCodec
    {
        private const int Version = 0x01353142;
        private const int Header = 4 + 1 + 4 * 9;

        public static byte[] Encode(SprintBest best)
        {
            if (best == null) throw new ArgumentNullException(nameof(best));
            using var memory = new MemoryStream();
            using var writer = new BinaryWriter(memory);
            writer.Write(Version);
            writer.Write(best.HasYaw);
            foreach (var e in best.Events)
            {
                writer.Write((byte)e.Action);
                writer.Write(e.Seconds);
            }
            writer.Write(ChallengeSave.Encode(best.Record, best.Ghost));
            using var sha = SHA256.Create();
            writer.Write(sha.ComputeHash(memory.ToArray()));
            return memory.ToArray();
        }

        public static bool TryDecode(byte[] bytes, SprintTrialRoute route, out SprintBest best)
        {
            best = null;
            if (bytes == null || route == null || bytes.Length <= Header + 32 ||
                bytes.Length > ChallengeSave.Limit + Header + 32) return false;
            using var sha = SHA256.Create();
            int size = bytes.Length - 32;
            if (!bytes.AsSpan(size).SequenceEqual(sha.ComputeHash(bytes, 0, size))) return false;
            using var reader = new BinaryReader(new MemoryStream(bytes, false));
            if (reader.ReadInt32() != Version || bytes[4] > 1) return false;
            bool yaw = reader.ReadBoolean();
            if (!ChallengeSave.TryDecode(bytes.AsSpan(Header, size - Header).ToArray(),
                route.Id, route.Revision, 4, out var record, out var ghost) || ghost == null) return false;
            var events = new SprintEvent[4];
            double previous = 0;
            for (int i = 0; i < events.Length; i++)
            {
                var action = (SprintAction)reader.ReadByte();
                double time = reader.ReadDouble(), split = record.CumulativeSeconds[i];
                if (action != route.Zones[i].Action || !(previous < time && time < split) ||
                    Math.Abs(ghost.Sample(split).Z - route.Zones[i].Exit) > 1) return false;
                events[i] = new SprintEvent(action, time);
                previous = split;
            }
            if (previous >= record.TotalSeconds || Math.Abs(ghost.Sample(0).Z - route.Start) > .01 ||
                Math.Abs(ghost.Sample(record.TotalSeconds).Z - route.Finish) > .01) return false;
            best = new SprintBest(record, ghost, yaw, events);
            return true;
        }
    }
}
