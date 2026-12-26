using System;

namespace ControllerFusion.FlowCore
{
    public enum TraceKind { Candidate, Proposed, Committed, Failed, Motion, Playback }

    public readonly struct FlowRecord
    {
        public readonly double Time;
        public readonly TraceKind Kind;
        public readonly FlowPhase Phase;
        public readonly FlowDecision Decision;
        public readonly ulong Trigger;
        public readonly float SpeedBefore, SpeedAfter, PlaybackPhase;
        public readonly int ClipId;

        public FlowRecord(double time, TraceKind kind, FlowPhase phase, in FlowDecision decision,
            float speedBefore, float speedAfter, float playbackPhase, int clipId = 0, ulong trigger = 0)
        {
            Time = time;
            Kind = kind;
            Phase = phase;
            Decision = decision;
            Trigger = trigger == 0 ? decision.Sequence : trigger;
            SpeedBefore = speedBefore;
            SpeedAfter = speedAfter;
            PlaybackPhase = playbackPhase;
            ClipId = clipId;
        }
    }

    // Single owner. Read oldest first between writes on the same thread.
    public sealed class FlowTelemetryRing
    {
        private readonly FlowRecord[] records;
        private int next;
        public int Count { get; private set; }
        public long Overwritten { get; private set; }

        public FlowTelemetryRing(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            records = new FlowRecord[capacity];
        }

        public void Clear()
        {
            Count = next = 0;
            Overwritten = 0;
        }

        public void Write(in FlowRecord record)
        {
            records[next] = record;
            if (++next == records.Length) next = 0;
            if (Count < records.Length) Count++;
            else Overwritten++;
        }

        public bool TryRead(int index, out FlowRecord record)
        {
            if (index < 0 || index >= Count)
            {
                record = default;
                return false;
            }
            int start = Count == records.Length ? next : 0;
            int tail = records.Length - start;
            record = records[index < tail ? start + index : index - tail];
            return true;
        }
    }
}
