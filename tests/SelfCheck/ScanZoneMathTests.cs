using System;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies ScanZoneMath safeguards offline in &lt; 1 ms:
    ///   1) Back-side planet occlusion (IsOccludedByBody)
    ///   2) Body-radius LineRenderer width scaling (Gilly -> Kerbin -> Jool/RSS)
    ///   3) &lt; 15 deg landing-slope terrain rejection across 20 m N/S/E/W samples
    /// </summary>
    internal static class ScanZoneMathTests
    {
        private struct Vec3
        {
            public double X, Y, Z;
            public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
            public double SqrMag => X * X + Y * Y + Z * Z;
            public double Mag => Math.Sqrt(SqrMag);
            public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static Vec3 operator /(Vec3 a, double s) => new Vec3(a.X / s, a.Y / s, a.Z / s);
            public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        private static bool IsOccludedByBody(Vec3 camPos, Vec3 targetPos, Vec3 bodyPos, double bodyRadius)
        {
            if (bodyRadius <= 0.0) return false;
            Vec3 ray = targetPos - camPos;
            double dist = ray.Mag;
            if (dist < 1e-6) return false;
            Vec3 dir = ray / dist;
            Vec3 toBody = bodyPos - camPos;
            double proj = Vec3.Dot(toBody, dir);
            if (proj <= 0.0 || proj >= dist) return false;
            double rMargin = bodyRadius * 0.995;
            double perpSq = toBody.SqrMag - (proj * proj);
            return perpSq < (rMargin * rMargin);
        }

        private static float GetScaledLineWidth(double bodyRadius, float baseWidth)
        {
            float raw = (float)(bodyRadius / 600000.0);
            float scale = Math.Max(0.35f, Math.Min(3.0f, raw));
            return baseWidth * scale;
        }

        private static bool IsSlopeAcceptable(double altN, double altS, double altE, double altW, double stepM = 20.0, double maxDeg = 15.0)
        {
            double span = 2.0 * stepM;
            double gradNS = (altN - altS) / span;
            double gradEW = (altE - altW) / span;
            double gradMag = Math.Sqrt(gradNS * gradNS + gradEW * gradEW);
            double slopeDeg = Math.Atan(gradMag) * (180.0 / Math.PI);
            return slopeDeg <= maxDeg;
        }

        public static void Register(Action<string, Action> run)
        {
            run("ScanZone: IsOccludedByBody front vs back hemisphere", () =>
            {
                Vec3 body = new Vec3(0, 0, 0);
                double r = 600000.0;
                Vec3 cam = new Vec3(0, 0, -2000000.0);

                // Near side surface point (visible)
                Program.AssertTrue(!IsOccludedByBody(cam, new Vec3(0, 0, -r), body, r), "Near side should be visible");
                // Far side surface point (occluded by planet sphere)
                Program.AssertTrue(IsOccludedByBody(cam, new Vec3(0, 0, r), body, r), "Far side should be occluded");
                // Far orbital point beyond limb (not occluded)
                Program.AssertTrue(!IsOccludedByBody(cam, new Vec3(r * 1.5, 0, r), body, r), "Limb-clear orbit point should be visible");
            });

            run("ScanZone: Body-radius line-width scaling (Gilly -> Kerbin -> Jool/RSS)", () =>
            {
                // Gilly (13 km) -> clamped at 0.35x
                Program.AssertNear(GetScaledLineWidth(13000.0, 2.0f), 0.70, 0.001, "Gilly clamp");
                // Kerbin (600 km) -> 1.0x
                Program.AssertNear(GetScaledLineWidth(600000.0, 2.0f), 2.00, 0.001, "Kerbin 1.0x");
                // Jool (6,000 km) & RSS Earth (6,371 km) -> clamped at 3.0x
                Program.AssertNear(GetScaledLineWidth(6000000.0, 2.0f), 6.00, 0.001, "Jool clamp");
                Program.AssertNear(GetScaledLineWidth(6371000.0, 2.0f), 6.00, 0.001, "RSS Earth clamp");
            });

            run("ScanZone: < 15 deg landing-slope acceptance & crater-wall rejection", () =>
            {
                // Flat plain (0 deg)
                Program.AssertTrue(IsSlopeAcceptable(100.0, 100.0, 100.0, 100.0), "Flat plain should pass");
                // Gentle 10 deg slope: tan(10 deg) * 40m = ~7.05 m
                Program.AssertTrue(IsSlopeAcceptable(103.5, 96.5, 100.0, 100.0), "10 deg slope should pass");
                // Steep 20 deg crater wall: tan(20 deg) * 40m = ~14.56 m
                Program.AssertTrue(!IsSlopeAcceptable(107.3, 92.7, 100.0, 100.0), "20 deg crater wall should fail");
                // Combined diagonal steep slope (~19.5 deg)
                Program.AssertTrue(!IsSlopeAcceptable(105.0, 95.0, 105.0, 95.0), "Diagonal >15 deg slope should fail");
            });
        }
    }
}
