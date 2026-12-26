#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MotionAudit
{
    internal sealed class Csv
    {
        private readonly string header;
        internal readonly List<string[]> Rows = new();
        internal Csv(string header) => this.header = header;

        internal void Add(params object?[] fields) =>
            Rows.Add(fields.Select(f => Convert.ToString(f, CultureInfo.InvariantCulture) ?? "").ToArray());

        private static string Quote(string value) =>
            value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";

        internal void Write(string directory, string name)
        {
            using var writer = new StreamWriter(Path.Combine(directory, name + ".csv"), false, new UTF8Encoding(false));
            writer.NewLine = "\n";
            writer.WriteLine(header);
            foreach (var row in Rows) writer.WriteLine(string.Join(",", row.Select(Quote)));
        }
    }

    public sealed class Report
    {
        private readonly Csv findings = new("code,severity,table,line,index,id,expected,actual,consumer,runtime");
        internal readonly Csv Coverage = new("prefix,expected,valid,missing,extra,conflict,invalid_first,unbound,attempts");
        internal readonly Csv Targets = new("prefix,table,line,id,expected_original,first_index,first_valid,first_original,first_clip,status,conflict,consumer,before_foreach,attempt_indices,last_index,last_clip,last_delay,offline_candidate");
        internal readonly Csv Trace = new("index,line,id,first_index,valid,original,baseline,clip,clipHuman,clipSeconds,eventDelay,action,attempt_order,last_for_original");
        public int ExitCode { get; private set; }
        public int Count => findings.Rows.Count;

        internal void Format(string code, Target row, string expected, string actual) =>
            Add(code, "format", row, expected, actual, "TSV", "audit withheld");

        internal void Add(string code, string severity, Target row, string expected, string actual,
            string consumer, string runtime)
        {
            findings.Add(code, severity, row.Table, row.Line, (row as Slot)?.Index, row.Id,
                expected, actual, consumer, runtime);
            ExitCode = Math.Max(ExitCode, severity == "format" ? 2 : severity == "error" ? 1 : 0);
        }

        public static Report Analyze(string directory)
        {
            var report = new Report();
            var input = new Tables(directory, report);
            if (report.ExitCode == 0) new Audit(input, report).Run();
            report.findings.Rows.Sort((a, b) =>
            {
                int order = string.CompareOrdinal(a[2], b[2]);
                if (order != 0) return order;
                order = int.Parse(a[3], CultureInfo.InvariantCulture).CompareTo(int.Parse(b[3], CultureInfo.InvariantCulture));
                if (order != 0) return order;
                order = string.CompareOrdinal(a[0], b[0]);
                return order != 0 ? order : string.CompareOrdinal(a[6], b[6]);
            });
            return report;
        }

        public void Write(string directory)
        {
            Directory.CreateDirectory(directory);
            findings.Write(directory, "findings");
            Coverage.Write(directory, "coverage");
            Targets.Write(directory, "targets");
            Trace.Write(directory, "trace");
        }
    }
}
