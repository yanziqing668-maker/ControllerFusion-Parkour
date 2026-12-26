using System;

namespace ControllerFusion.StrideCore
{
    public readonly struct CycleContacts
    {
        public readonly float Left;
        public readonly float Right;
        public readonly bool Mirrored;

        public CycleContacts(float left, float right, bool mirrored = false)
        {
            Left = left;
            Right = right;
            Mirrored = mirrored;
        }

        internal double LeftStart => Mirrored ? Right : Left;
        internal double RightStart => Mirrored ? Left : Right;

        internal bool Valid => Left >= 0 && Left <= 1 && Right >= 0 && Right <= 1 &&
            Math.Abs(LeftStart - RightStart) >= 0.0001 && Math.Abs(LeftStart - RightStart) <= 0.9999;
    }

    public static class PhaseMapper
    {
        // Contacts are authored before mirroring. Failure preserves the normalized
        // source clock (zero if invalid), without promising support alignment.
        public static bool TryMap(CycleContacts source, CycleContacts target, float current, out float start)
        {
            start = float.IsFinite(current) ? Normalize(current) : 0;
            if (!source.Valid || !target.Valid || !float.IsFinite(current))
                return false;

            double offset = Wrap(Wrap(current) - source.LeftStart);
            double leftSpan = Wrap(source.RightStart - source.LeftStart);
            double targetSpan = Wrap(target.RightStart - target.LeftStart);
            start = offset < leftSpan
                ? Normalize(target.LeftStart + offset / leftSpan * targetSpan)
                : Normalize(target.RightStart + (offset - leftSpan) / (1 - leftSpan) * (1 - targetSpan));
            return true;
        }

        private static double Wrap(double value) => value - Math.Floor(value);
        private static float Normalize(double value)
        {
            float result = (float)Wrap(value);
            return result >= 1 ? 0 : result;
        }
    }
}
