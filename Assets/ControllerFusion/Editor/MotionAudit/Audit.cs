#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MotionAudit
{
    internal sealed class Audit
    {
        private readonly Tables input;
        private readonly Report report;
        private readonly Target[] targets;
        private readonly Dictionary<string, Target> controller;
        private readonly ILookup<string, Target> expected;
        private readonly ILookup<string, Slot> byId, byOriginal, writes;

        internal Audit(Tables input, Report report)
        {
            this.input = input;
            this.report = report;
            controller = input.Controller.ToDictionary(c => c.Key, StringComparer.Ordinal);
            targets = input.Required.Concat(input.Controller.Where(c => c.Human)).ToArray();
            expected = targets.ToLookup(t => t.Id, StringComparer.Ordinal);
            // Lookup preserves array order within each group, including invalid first matches.
            byId = input.Slots.ToLookup(s => s.Id, StringComparer.Ordinal);
            byOriginal = input.Slots.Where(s => s.Original != "")
                .ToLookup(s => s.Original, StringComparer.Ordinal);
            writes = input.Slots.Where(s => s.Action == "attempt").ToLookup(s => s.Original, StringComparer.Ordinal);
        }

        private static string Indices(IEnumerable<Slot> slots) =>
            string.Join("|", slots.Select(s => s.Index.ToString(CultureInfo.InvariantCulture)));

        internal void Run()
        {
            int order = 0;
            foreach (var s in input.Slots)
            {
                var first = byId[s.Id].First();
                var last = writes[s.Original].LastOrDefault();
                report.Trace.Add(s.Index, s.Line, s.Id, first.Index, s.Valid, s.Original, s.Baseline,
                    s.Clip, s.ClipHuman, s.SecondsText, s.DelayText, s.Action, s.Action == "attempt" ? ++order : null,
                    last?.Index);
                CheckSlot(s, first);
            }
            foreach (var group in byId.Where(g => g.First().Animator && g.Count() > 1))
            {
                var sources = group.Where(s => s.Original != "").ToArray();
                if (sources.Length == 0) continue;
                var different = sources.FirstOrDefault(s => s.Original != sources[0].Original);
                if (different != null)
                    report.Add("MULTIPLE_ID_ORIGINALS", "error", different, sources[0].Original,
                        string.Join("|", sources.Select(s => s.Original)), Routes.Find + " + " + Routes.Loop,
                        "one ID lookup; separate original targets at indices=" + Indices(sources));
            }
            foreach (var group in byOriginal.Where(g => g.Count() > 1))
            {
                var attempts = writes[group.Key];
                var last = attempts.LastOrDefault();
                string detail = "original=" + group.Key + " indices=" + Indices(group);
                string effect = "attempts=" + Indices(attempts) + " last=" +
                    (last == null ? "none" : last.Index.ToString(CultureInfo.InvariantCulture) + " clip=" + last.Clip);
                report.Add("DUPLICATE_ORIGINAL", "warning", group.Skip(1).First(), "unique original",
                    detail, Routes.Loop, effect);
                if (attempts.Count() > 1)
                    report.Add("WRITE_CONFLICT", "error", attempts.Skip(1).First(), "at most one attempt",
                        detail, Routes.Loop, effect);
            }

            var prefixes = targets.Select(t => t.Prefix).Concat(input.Slots.Select(s => s.Prefix))
                .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal);
            foreach (var prefix in prefixes)
            {
                var wanted = targets.Where(t => t.Prefix == prefix).ToArray();
                int valid = 0, missing = 0, conflicts = 0, invalid = 0, unbound = 0;
                foreach (var t in wanted)
                {
                    string status = Resolve(t, out bool conflict);
                    if (conflict) conflicts++;
                    switch (status)
                    {
                        case "valid": valid++; break;
                        case "missing": missing++; break;
                        case "invalid": invalid++; break;
                        case "unbound": unbound++; break;
                    }
                }
                var rows = input.Slots.Where(s => s.Prefix == prefix);
                report.Coverage.Add(prefix, wanted.Length, valid, missing,
                    rows.Count(s => !expected.Contains(s.Id)), conflicts, invalid, unbound,
                    rows.Count(s => s.Action == "attempt"));
            }
        }

        private void CheckSlot(Slot s, Slot first)
        {
            string consumer = Routes.Consumer(s);
            string route = !s.Animator && !expected.Contains(s.Id) ? "no consumer evidence" : Routes.BeforeLoop(s, first);
            string runtime = "first=" + first.Index.ToString(CultureInfo.InvariantCulture) + " " + route + " / " + s.Action;
            if (string.IsNullOrWhiteSpace(s.Id))
                report.Add("BLANK_ID", "error", s, "nonblank ID", s.Id, Routes.Find, runtime);
            else if (s.Prefix is not ("Pose" or "Root" or "Movement" or "Animator"))
                report.Add("UNKNOWN_PREFIX", "warning", s, "Pose/Root/Movement/Animator", s.Id, Routes.Find, runtime);
            else if (string.IsNullOrWhiteSpace(s.Id.Substring(s.Prefix.Length + 1)))
                report.Add("BLANK_NAME", "error", s, "nonblank suffix", s.Id, consumer, runtime);
            if (!expected.Contains(s.Id))
                report.Add("EXTRA_ID", "warning", s, "required or human controller ID", s.Id, consumer, runtime);
            if (first != s)
                report.Add("DUPLICATE_ID", "error", s, "unique ID", Indices(byId[s.Id]), Routes.Find, runtime);
            if (!s.Valid)
                report.Add("INVALID_SLOT", "error", s, "MotionSlot.Valid=True", "False", consumer, runtime);
            if (s.Valid && (s.Clip == "" || !s.ClipHuman || s.Seconds <= .01f || s.Delay < 0 || s.Delay >= s.Seconds))
                report.Add("INCONSISTENT_VALID", "error", s, "human clip, length>0.01, 0<=delay<length",
                    "Valid=True contradicts clip fields", "MotionSlot.Valid", runtime);
            if (s.Baseline == "")
                report.Add("NO_BASELINE", "warning", s, "restore source", "null", "MotionSlot.baseline", "restore unavailable");
            if (!s.Animator)
            {
                if (s.Original != "" && !controller.ContainsKey(s.Original))
                    report.Add("FOREIGN_ORIGINAL", "warning", s, "null or controller key", s.Original,
                        Routes.Loop, "non-Animator original ignored");
                return;
            }

            string keys = string.Join("|", expected[s.Id].Select(t => t.Key));
            if (s.Original == "")
                report.Add("NO_ORIGINAL", "error", s, keys == "" ? "controller key" : keys, "null", consumer, runtime);
            else if (!controller.TryGetValue(s.Original, out var obj))
                report.Add("FOREIGN_ORIGINAL", "error", s, keys == "" ? "controller key" : keys, s.Original,
                    consumer, runtime + " / effect unknown outside controller");
            else
            {
                if (obj.Id != s.Id)
                    report.Add("NAME_MISMATCH", "error", s, obj.Id, s.Id + " -> " + obj.Key, consumer, runtime);
                if (!obj.Human)
                    report.Add("NONHUMAN_ORIGINAL", "warning", s, "human controller key", obj.Key, consumer, runtime);
            }
        }

        private string Resolve(Target t, out bool conflict)
        {
            var matches = byId[t.Id];
            var first = matches.FirstOrDefault();
            var attempts = writes[t.Key];
            var last = attempts.LastOrDefault();
            string before = Routes.BeforeLoop(t, first);
            if (t.Id == "Pose/HangSwing" && first?.Valid != true)
            {
                var hang = input.Controller.Where(c => c.Id == "Animator/Hanging Idle").ToArray();
                before = hang.Length switch
                {
                    0 => "no controller Hanging Idle; unbound",
                    1 => "controller Hanging Idle candidate " + hang[0].Key,
                    _ => "first controller Hanging Idle; runtime order unknown"
                };
            }
            string candidate = last == null ? before :
                "foreach index=" + last.Index.ToString(CultureInfo.InvariantCulture) + " clip=" + last.Clip;
            if (t.Id == "Animator/B_HumanoidRun") candidate += " / UpdateGait may swap boost/jog";
            string consumer = Routes.Consumer(t);
            string runtime = last == null ? candidate : before + " / " + candidate;
            bool ambiguous = t.Animator && expected[t.Id].Count() > 1;
            bool wrong = t.Animator && first != null && first.Original != t.Key;
            conflict = ambiguous || matches.Count() > 1 || wrong || byOriginal[t.Key].Count() > 1 ||
                (t.Animator && byOriginal[t.Key].Any(s => s.Animator && s.Id != t.Id));
            string status = first == null ? "missing" : !first.Valid ? "invalid" : wrong ? "unbound" : "valid";

            if (ambiguous)
                report.Add("AMBIGUOUS_NAME", "error", t, "unique human controller name",
                    string.Join("|", expected[t.Id].Select(c => c.Key)), consumer, before);
            if (first == null)
                report.Add("MISSING_ID", "error", t, t.Id, "absent", consumer, runtime);
            if (t.Animator && !matches.Any(s => s.Original == t.Key))
                report.Add("MISSING_BINDING", "error", t, t.Key,
                    string.Join("|", matches.Select(s => s.Original)), consumer, runtime);
            if (wrong)
                report.Add("FIRST_TARGET_MISMATCH", "error", first!, t.Key, first!.Original,
                    consumer, runtime);
            if (last != null && last != first)
                report.Add("LOOKUP_WRITE_DIVERGENCE", "error", last, t.Id + " first index=" + Indices(matches.Take(1)),
                    t.Key + " last index=" + last.Index.ToString(CultureInfo.InvariantCulture), consumer, runtime);

            report.Targets.Add(t.Prefix, t.Table, t.Line, t.Id, t.Key, first?.Index, first?.Valid,
                first?.Original, first?.Clip, status, conflict, consumer, before, Indices(attempts),
                last?.Index, last?.Clip, last?.DelayText, candidate);
            return status;
        }
    }
}
