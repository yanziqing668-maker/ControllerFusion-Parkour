using System;

namespace ControllerFusion.Samples
{
    public readonly struct ChallengeGate
    {
        private readonly double x, y, z, nx, nz, halfWidth, halfHeight;

        internal bool IsValid => halfWidth > 0;

        public ChallengeGate(double x, double y, double z, double normalX, double normalZ,
            double halfWidth, double halfHeight)
        {
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) ||
                !double.IsFinite(normalX) || !double.IsFinite(normalZ) ||
                !double.IsFinite(halfWidth) || !double.IsFinite(halfHeight) ||
                halfWidth <= 0 || halfHeight <= 0)
                throw new ArgumentException("Gate coordinates must be finite and extents positive.");

            double scale = Math.Max(Math.Abs(normalX), Math.Abs(normalZ));
            if (scale == 0)
                throw new ArgumentException("Gate normal cannot be zero.");

            normalX /= scale;
            normalZ /= scale;
            double length = Math.Sqrt(normalX * normalX + normalZ * normalZ);
            nx = normalX / length;
            nz = normalZ / length;
            this.x = x;
            this.y = y;
            this.z = z;
            this.halfWidth = halfWidth;
            this.halfHeight = halfHeight;
        }

        internal bool TryCross(double ax, double ay, double az, double bx, double by, double bz,
            out double fraction)
        {
            fraction = 0;
            double a = (ax - x) * nx + (az - z) * nz;
            double b = (bx - x) * nx + (bz - z) * nz;
            if (!(a < 0 && b >= 0))
                return false;

            double scale = Math.Max(-a, b);
            fraction = (-a / scale) / (b / scale - a / scale);
            double dx = (ax - x) * (1 - fraction) + (bx - x) * fraction;
            double dz = (az - z) * (1 - fraction) + (bz - z) * fraction;
            double dy = (ay - y) * (1 - fraction) + (by - y) * fraction;
            return Math.Abs(dx * nz - dz * nx) <= halfWidth && Math.Abs(dy) <= halfHeight;
        }
    }
}
