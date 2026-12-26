using System;
using System.Collections.Generic;

namespace ControllerFusion.Samples
{
    public enum SprintAction { Unknown, Move, Vault, Slide, Rise, Roll, Air }

    public readonly struct SprintFrame
    {
        public readonly double Time, X, Y, Z;
        public readonly double? Yaw;
        public readonly SprintAction Action;
        public SprintFrame(double time, double x, double y, double z, SprintAction action, double? yaw = null)
        {
            Time = time; X = x; Y = y; Z = z; Action = action; Yaw = yaw;
        }
    }

    public readonly struct SprintZone
    {
        public readonly SprintAction Action;
        public readonly double Begin, EvidenceEnd, Exit, Floor;
        public SprintZone(SprintAction action, double begin, double evidenceEnd, double exit, double floor)
        {
            Action = action; Begin = begin; EvidenceEnd = evidenceEnd; Exit = exit; Floor = floor;
        }
    }

    public sealed class SprintTrialRoute
    {
        public static readonly SprintTrialRoute H = new SprintTrialRoute("H", 18, 5, 1, 6, 72, 0,
            new SprintZone(SprintAction.Vault, 9, 11.5, 12.6, 6),
            new SprintZone(SprintAction.Slide, 20, 22.54, 25.4, 6),
            new SprintZone(SprintAction.Rise, 29, 30, 31, 8.78),
            new SprintZone(SprintAction.Roll, 44, 65, 69, 0));

        public readonly string Id;
        public readonly int Revision;
        public readonly double HalfWidth, Start, Finish;
        public readonly IReadOnlyList<SprintZone> Zones;
        internal readonly ChallengeGate[] Gates;

        public SprintTrialRoute(string id, int revision, double width, double start, double startY,
            double finish, double finishY, params SprintZone[] zones)
        {
            ChallengeGate Gate(double z, double y) => new ChallengeGate(0, y, z, 0, 1, width, .5);
            if (zones == null || zones.Length != 4) throw new ArgumentException(nameof(zones));
            Id = id; Revision = revision; HalfWidth = width; Start = start; Finish = finish;
            Zones = Array.AsReadOnly((SprintZone[])zones.Clone());
            Gates = new ChallengeGate[6];
            Gates[0] = Gate(start, startY);
            double previous = start;
            for (int i = 0; i < 4; i++)
            {
                var z = Zones[i];
                if ((int)z.Action != i + 2 || !(previous < z.Begin && z.Begin < z.EvidenceEnd && z.EvidenceEnd < z.Exit))
                    throw new ArgumentException(nameof(zones));
                Gates[i + 1] = Gate(z.Exit, z.Floor);
                previous = z.Exit;
            }
            if (!(previous < finish)) throw new ArgumentException(nameof(finish));
            Gates[5] = Gate(finish, finishY);
        }
    }
}
