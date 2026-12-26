using System;
using System.IO;
using System.Security.Cryptography;
using System.Buffers.Binary;

namespace ControllerFusion.Samples
{
    public static class ChallengeSave
    {
        public const int Limit = 800000;
        private const int Version = 0x01363042;

        public static byte[] Encode(ChallengeRecord record, ChallengeGhost ghost = null)
        {
            byte[] score = ChallengeRecordCodec.Encode(record);
            if (ghost != null && (ghost.CourseId != record.CourseId ||
                ghost.CourseRevision != record.CourseRevision || ghost.TotalSeconds != record.TotalSeconds))
                throw new ArgumentException(nameof(ghost));
            byte[] track = ghost == null ? Array.Empty<byte>() : ChallengeGhostCodec.Encode(ghost);
            using var sha = SHA256.Create();
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(Version);
            writer.Write(score.Length);
            writer.Write(score);
            writer.Write(sha.ComputeHash(stream.ToArray()));
            writer.Write(track.Length);
            writer.Write(track);
            writer.Write(sha.ComputeHash(stream.ToArray()));
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] bytes, string id, int revision, int checkpoints,
            out ChallengeRecord record, out ChallengeGhost ghost)
        {
            record = null;
            ghost = null;
            if (bytes == null || bytes.Length < 40 || bytes.Length > Limit ||
                BinaryPrimitives.ReadInt32LittleEndian(bytes) != Version) return false;
            int size = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4));
            if (size <= 0 || size > bytes.Length - 40) return false;
            using var sha = SHA256.Create();
            if (!bytes.AsSpan(8 + size, 32).SequenceEqual(sha.ComputeHash(bytes, 0, 8 + size)) ||
                !ChallengeRecordCodec.TryDecode(bytes.AsSpan(8, size).ToArray(), id, revision,
                    checkpoints, out record)) return false;

            int offset = size + 40;
            int length = bytes.Length - offset - 36;
            if (length > 0 && BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset)) == length &&
                bytes.AsSpan(bytes.Length - 32).SequenceEqual(sha.ComputeHash(bytes, 0, bytes.Length - 32)))
                ChallengeGhostCodec.TryDecode(bytes.AsSpan(offset + 4, length).ToArray(), record, out ghost);
            return true;
        }
    }

    public interface IChallengeFiles
    {
        byte[] Read(string path);
        void Commit(string path, byte[] data, bool backup);
    }

    public sealed class ChallengeFiles : IChallengeFiles
    {
        public byte[] Read(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked save file");
                using var reader = new BinaryReader(File.OpenRead(path));
                return reader.ReadBytes(ChallengeSave.Limit + 1);
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        public void Commit(string path, byte[] data, bool backup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    file.Write(data, 0, data.Length);
                    file.Flush(true);
                }
                if (File.Exists(path))
                    File.Replace(temp, path, backup ? path + ".bak" : null);
                else File.Move(temp, path);
            }
            finally { File.Delete(temp); }
        }
    }

    public sealed class ChallengeStore
    {
        private readonly string root;
        private readonly IChallengeFiles files;

        public ChallengeStore(string directory, IChallengeFiles files = null)
        {
            root = Path.GetFullPath(directory);
            this.files = files ?? new ChallengeFiles();
        }

        private string Location(string id, int revision)
        {
            using var sha = SHA256.Create();
            string name = BitConverter.ToString(sha.ComputeHash(ChallengeRecord.Utf8.GetBytes(id)));
            return Path.Combine(root, name + "." + revision.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".b06");
        }

        private static bool FileError(Exception e) => e is IOException ||
            e is UnauthorizedAccessException || e is NotSupportedException || e is System.Security.SecurityException;

        public bool Load(string id, int revision, int checkpoints, out ChallengeRecord record,
            out ChallengeGhost ghost)
        {
            ChallengeRecord.ValidateCourse(id, revision, checkpoints);
            string path = Location(id, revision);
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (ChallengeSave.TryDecode(files.Read(candidate), id, revision, checkpoints,
                        out record, out ghost)) return true;
                }
                catch (Exception e) when (FileError(e)) { }
            }
            record = null;
            ghost = null;
            return false;
        }

        internal bool Write(ChallengeRecord record, ChallengeGhost ghost)
        {
            try
            {
                string path = Location(record.CourseId, record.CourseRevision);
                bool backup = ChallengeSave.TryDecode(files.Read(path), record.CourseId,
                    record.CourseRevision, record.CheckpointCount, out _, out _);
                files.Commit(path, ChallengeSave.Encode(record, ghost), backup);
                return true;
            }
            catch (Exception e) when (FileError(e)) { return false; }
        }
    }

    public sealed partial class ChallengeRace
    {
        public bool Save(ChallengeStore store)
        {
            if (!Dirty) return true;
            if (!store.Write(Best, BestGhost)) return false;
            Dirty = false;
            return true;
        }
    }
}
