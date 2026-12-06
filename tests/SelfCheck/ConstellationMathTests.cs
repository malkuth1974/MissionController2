using System;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies Constellation Phasing signed phase-angle math, -180/+180 wraparound,
    /// equatorial/polar/retrograde orbit normals, and +/-6 deg / +/-0.5% lock hysteresis.
    /// </summary>
    internal static class ConstellationMathTests
    {
        private struct Vec3
        {
            public double X, Y, Z;
            public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
            public double Mag => Math.Sqrt(X * X + Y * Y + Z * Z);
            public Vec3 Normalized()
            {
                double m = Mag;
                return m > 1e-12 ? new Vec3(X / m, Y / m, Z / m) : new Vec3(0, 0, 0);
            }
            public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            public static Vec3 Cross(Vec3 a, Vec3 b) =>
                new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        /// <summary>
        /// Computes signed phase angle (-180..+180 deg) from reference vessel to target vessel
        /// around the given orbit normal vector.
        /// </summary>
        private static double SignedPhaseAngleDeg(Vec3 refPos, Vec3 targetPos, Vec3 orbitNormal)
        {
            Vec3 r = refPos.Normalized();
            Vec3 t = targetPos.Normalized();
            Vec3 n = orbitNormal.Normalized();

            double cosA = Math.Max(-1.0, Math.Min(1.0, Vec3.Dot(r, t)));
            double sinA = Vec3.Dot(n, Vec3.Cross(r, t));
            return Math.Atan2(sinA, cosA) * (180.0 / Math.PI);
        }

        private static bool IsWithinWedgeAndPeriod(double signedDeg, double targetDeg, double tolDeg, double periodA, double periodB, double maxPeriodDiffPct)
        {
            // Shortest angular distance across -180/+180 wraparound
            double diff = ((signedDeg - targetDeg + 540.0) % 360.0) - 180.0;
            double periodPct = Math.Abs(periodA - periodB) / Math.Max(1e-6, periodB) * 100.0;
            return Math.Abs(diff) <= tolDeg && periodPct <= maxPeriodDiffPct;
        }

        public static void Register(Action<string, Action> run)
        {
            run("Constellation: Equatorial 0/90/180 deg signed angles", () =>
            {
                var n = new Vec3(0, 1, 0);
                var r = new Vec3(1, 0, 0);
                Program.AssertNear(SignedPhaseAngleDeg(r, new Vec3(1, 0, 0), n), 0.0, 0.01, "0 deg");
                Program.AssertNear(SignedPhaseAngleDeg(r, new Vec3(0, 0, -1), n), 90.0, 0.01, "+90 deg");
                Program.AssertNear(SignedPhaseAngleDeg(r, new Vec3(0, 0, 1), n), -90.0, 0.01, "-90 deg");
                Program.AssertNear(Math.Abs(SignedPhaseAngleDeg(r, new Vec3(-1, 0, 0), n)), 180.0, 0.01, "180 deg");
            });

            run("Constellation: Polar (90 deg inc) & Retrograde (180 deg inc) normals", () =>
            {
                // Polar orbit in X-Y plane, normal along +Z
                var polarN = new Vec3(0, 0, 1);
                Program.AssertNear(SignedPhaseAngleDeg(new Vec3(1, 0, 0), new Vec3(0, 1, 0), polarN), 90.0, 0.01, "Polar +90");

                // Retrograde orbit, normal along -Y
                var retroN = new Vec3(0, -1, 0);
                Program.AssertNear(SignedPhaseAngleDeg(new Vec3(1, 0, 0), new Vec3(0, 0, 1), retroN), 90.0, 0.01, "Retrograde +90");
            });

            run("Constellation: -180/+180 wraparound & +/-6 deg / +/-0.5% lock hysteresis", () =>
            {
                // Target 180 deg, actual -175 deg -> 5 deg error (inside +/-6 deg)
                Program.AssertTrue(IsWithinWedgeAndPeriod(-175.0, 180.0, 6.0, 1800.0, 1805.0, 0.5), "Inside wedge & period");
                // Actual -173 deg -> 7 deg error (outside +/-6 deg)
                Program.AssertTrue(!IsWithinWedgeAndPeriod(-173.0, 180.0, 6.0, 1800.0, 1800.0, 0.5), "Outside wedge");
                // Period 1815 vs 1800 -> 0.83% (outside +/-0.5%)
                Program.AssertTrue(!IsWithinWedgeAndPeriod(180.0, 180.0, 6.0, 1815.0, 1800.0, 0.5), "Outside period");
            });
        }
    }
}
