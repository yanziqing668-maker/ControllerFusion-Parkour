#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MotionAudit
{
    internal class Target
    {
        internal readonly string Table, Id, Key;
        internal readonly int Line;
        internal readonly bool Human;
        internal Target(string table, int line, string id, string key = "", bool human = false)
        {
            Table = table;
            Line = line;
            Id = id;
            Key = key;
            Human = human;
        }

        internal string Prefix
        {
            get
            {
                int slash = Id.IndexOf('/');
                return slash > 0 ? Id.Substring(0, slash) : "(other)";
            }
        }
        internal bool Animator => Id.StartsWith("Animator/", StringComparison.Ordinal);
    }

    internal sealed class Slot : Target
    {
        internal readonly int Index;
        internal readonly bool Valid, ClipHuman;
        internal readonly string Original, Baseline, Clip;
        internal readonly float Seconds, Delay;
        // Unity Mono and .NET use different round-trip formatting for some identical floats.
        internal readonly string SecondsText, DelayText;

        internal Slot(int index, string id, bool valid, string original, string baseline,
            string clip, bool clipHuman, string seconds, string delay) : base("slots.tsv", index + 2, id)
        {
            Index = index;
            Valid = valid;
            Original = original;
            Baseline = baseline;
            Clip = clip;
            ClipHuman = clipHuman;
            Seconds = Tables.Number(seconds, "clipSeconds");
            Delay = Tables.Number(delay, "eventDelay");
            SecondsText = seconds;
            DelayText = delay;
        }

        internal string Action => !Animator ? "non-animator" :
            Original == "" ? "no-original" : !Valid ? "invalid" :
            Clip == Original && Delay == 0 ? "identity-skip" : "attempt";
    }

    internal sealed class Tables
    {
        internal readonly List<Slot> Slots = new();
        internal readonly List<Target> Controller = new();
        internal readonly List<Target> Required = new();
        private readonly Report report;
        private readonly string directory;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal Tables(string directory, Report report)
        {
            this.directory = directory;
            this.report = report;
            var indices = new HashSet<int>();
            Read("slots.tsv", "index\tid\tvalid\toriginal\tbaseline\tclip\tclipHuman\tclipSeconds\teventDelay", 1,
                (row, f) =>
                {
                    if (f[0].IndexOf('\0') >= 0 || !int.TryParse(f[0], NumberStyles.None, Inv, out int index))
                        throw new FieldError("INDEX", "nonnegative Int32", f[0]);
                    if (!indices.Add(index))
                        throw new FieldError("DUPLICATE_INDEX", "unique index", f[0]);
                    if (index != row.Line - 2)
                        throw new FieldError("INDEX_ORDER", (row.Line - 2).ToString(Inv), f[0]);
                    Slots.Add(new Slot(index, f[1], Flag(f[2], "valid"), Key(f[3], "original"),
                        Key(f[4], "baseline"), Key(f[5], "clip"), Flag(f[6], "clipHuman"),
                        f[7], f[8]));
                });

            var keys = new HashSet<string>(StringComparer.Ordinal);
            Read("controller.tsv", "key\tname\thumanMotion", 1, (row, f) =>
            {
                string key = Key(f[0], "key");
                if (!keys.Add(key)) throw new FieldError("DUPLICATE_KEY", "distinct controller key", key);
                Controller.Add(new Target(row.Table, row.Line, "Animator/" + f[1], key, Flag(f[2], "humanMotion")));
            });

            var ids = new HashSet<string>(StringComparer.Ordinal);
            Read("required.tsv", "id", 0, (row, f) =>
            {
                if (row.Prefix is not ("Root" or "Pose" or "Movement") ||
                    string.IsNullOrWhiteSpace(row.Id.Substring(row.Prefix.Length + 1)) || !ids.Add(row.Id))
                    throw new FieldError("REQUIRED_ID", "distinct Pose/Root/Movement ID", row.Id);
                Required.Add(row);
            });
        }

        private void Read(string table, string header, int idColumn, Action<Target, string[]> accept)
        {
            int line = 0;
            try
            {
                using var reader = new StreamReader(Path.Combine(directory, table), new UTF8Encoding(true, true), false);
                string? actual = reader.ReadLine();
                if (actual != header)
                {
                    report.Format("HEADER", new Target(table, 1, ""), header, actual ?? "<EOF>");
                    return;
                }
                line = 1;
                int count = header.Split('\t').Length;
                while (reader.ReadLine() is string text)
                {
                    line++;
                    var fields = text.Split('\t');
                    var row = new Target(table, line, fields.Length > idColumn ? fields[idColumn] : "");
                    if (fields.Length != count)
                    {
                        report.Format("COLUMNS", row, count.ToString(Inv), fields.Length.ToString(Inv));
                        continue;
                    }
                    try { accept(row, fields); }
                    catch (FieldError error) { report.Format(error.Code, row, error.Expected, error.Actual); }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
            {
                report.Format("READ", new Target(table, line + 1, ""), "readable UTF-8", ex.GetType().Name);
            }
        }

        private sealed class FieldError : Exception
        {
            internal readonly string Code, Expected, Actual;
            internal FieldError(string code, string expected, string actual)
            {
                Code = code;
                Expected = expected;
                Actual = actual;
            }
        }

        private static bool Flag(string text, string field)
        {
            if (text.Equals("True", StringComparison.OrdinalIgnoreCase)) return true;
            if (text.Equals("False", StringComparison.OrdinalIgnoreCase)) return false;
            throw new FieldError("BOOLEAN", field + " True/False", text);
        }

        internal static float Number(string text, string field)
        {
            const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint |
                                       NumberStyles.AllowExponent;
            if (text.IndexOf('\0') >= 0 || !float.TryParse(text, style, Inv, out float value) || !float.IsFinite(value))
                throw new FieldError("NUMBER", field + " finite invariant float", text);
            return value;
        }

        // Store canonical keys so casing and signed decimal spelling cannot split one object.
        private static string Key(string text, string field)
        {
            if (text == "" && field != "key") return "";
            if (text.Length < 34 || text[32] != ':' || text.IndexOf('\0') >= 0 ||
                !Guid.TryParseExact(text.Substring(0, 32), "N", out var guid) ||
                !long.TryParse(text.Substring(33), NumberStyles.AllowLeadingSign, Inv, out long local))
                throw new FieldError("OBJECT_KEY", field + " GUID(N):Int64", text);
            return guid.ToString("N") + ":" + local.ToString(Inv);
        }
    }
}
