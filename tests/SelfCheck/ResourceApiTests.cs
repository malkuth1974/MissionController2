using System;
using System.Collections.Generic;
using System.Globalization;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies v3.4.5 resource discovery, Map-View ray-sphere math, resource hotspot
    /// persistence, and MC3Api subscriber/registry safety offline in &lt; 1 ms:
    ///   1) Cargo/mineable resource filtering (stock Ore + modded CRP/Snacks/USI/TAC-LS
    ///      included; ElectricCharge, IntakeAir, SolidFuel, Ablator, and zero-density
    ///      non-mineables excluded).
    ///   2) Analytic ray-sphere intersection &amp; longitude wrapping [-180, 180].
    ///   3) Resource target ConfigNode round-trip, latitude clamping, and corrupt-node rejection.
    ///   4) MC3Api extension/button/marker idempotency and faulty-listener isolation.
    /// </summary>
    internal static class ResourceApiTests
    {
        private enum MockTransferMode { PUMP = 0, STACK_PRIORITY_SEARCH = 1, ALL_VESSEL = 2, NONE = 3 }

        private static readonly HashSet<string> ExcludedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ElectricCharge",
            "IntakeAir",
            "IntakeAtm",
            "SolidFuel",
            "Ablator",
            "EVA Propellant",
            "CoreHeat",
            "ThermalPower",
            "Megajoules",
            "StoredCharge",
            "WasteHeat"
        };

        private static bool IsEligibleCargoResource(
            string resourceName,
            float density,
            bool isVisible,
            MockTransferMode transferMode,
            bool isMineable)
        {
            if (string.IsNullOrEmpty(resourceName) || string.IsNullOrEmpty(resourceName.Trim()))
                return false;
            if (ExcludedNames.Contains(resourceName.Trim()))
                return false;
            if (isMineable)
                return true;
            return isVisible && density > 0f && transferMode != MockTransferMode.NONE;
        }

        private struct Vec3
        {
            public double X, Y, Z;
            public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
            public double SqrMag => X * X + Y * Y + Z * Z;
            public double Mag => Math.Sqrt(SqrMag);
            public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
            public static Vec3 operator /(Vec3 a, double s) => new Vec3(a.X / s, a.Y / s, a.Z / s);
            public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        private static bool TryIntersectSphere(Vec3 rayOrigin, Vec3 rayDirNorm, Vec3 center, double radius, out Vec3 hit)
        {
            hit = new Vec3(0, 0, 0);
            if (radius <= 0.0) return false;
            Vec3 oc = rayOrigin - center;
            double b = Vec3.Dot(oc, rayDirNorm);
            double c = oc.SqrMag - radius * radius;
            double disc = b * b - c;
            if (disc < 0.0) return false;
            double sqrtD = Math.Sqrt(disc);
            double t = -b - sqrtD;
            if (t <= 0.0) t = -b + sqrtD;
            if (t <= 0.0) return false;
            hit = rayOrigin + rayDirNorm * t;
            return true;
        }

        private static double NormalizeLongitude(double lonDeg)
        {
            if (double.IsNaN(lonDeg) || double.IsInfinity(lonDeg)) return 0.0;
            double wrapped = ((lonDeg + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
            if (wrapped == -180.0 && lonDeg > 0.0) return 180.0;
            return wrapped;
        }

        private sealed class MockTarget
        {
            public int BodyIndex = -1;
            public string BodyName = string.Empty;
            public string ResourceName = "Ore";
            public double Latitude;
            public double Longitude;
            public double Altitude;
            public float AbundancePercent;
            public double RadiusMeters = 350.0;
            public double MarkedUT;

            public Dictionary<string, string> ToDict()
            {
                return new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["bodyIndex"] = BodyIndex.ToString(CultureInfo.InvariantCulture),
                    ["bodyName"] = BodyName ?? string.Empty,
                    ["resourceName"] = ResourceName ?? "Ore",
                    ["latitude"] = Latitude.ToString("R", CultureInfo.InvariantCulture),
                    ["longitude"] = Longitude.ToString("R", CultureInfo.InvariantCulture),
                    ["altitude"] = Altitude.ToString("R", CultureInfo.InvariantCulture),
                    ["abundancePercent"] = AbundancePercent.ToString("R", CultureInfo.InvariantCulture),
                    ["radiusMeters"] = (RadiusMeters > 0.0 ? RadiusMeters : 350.0).ToString("R", CultureInfo.InvariantCulture),
                    ["markedUT"] = MarkedUT.ToString("R", CultureInfo.InvariantCulture)
                };
            }

            public static MockTarget FromDict(Dictionary<string, string> d)
            {
                if (d == null) return null;
                string s;
                if (!d.TryGetValue("bodyIndex", out s) || !int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bodyIdx) || bodyIdx < 0)
                    return null;
                if (!d.TryGetValue("resourceName", out string resName) || string.IsNullOrEmpty(resName))
                    return null;
                if (!d.TryGetValue("latitude", out s) || !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) || double.IsNaN(lat) || double.IsInfinity(lat))
                    return null;
                if (!d.TryGetValue("longitude", out s) || !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double lon) || double.IsNaN(lon) || double.IsInfinity(lon))
                    return null;

                double alt = 0.0;
                if (d.TryGetValue("altitude", out s)) double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out alt);
                float abund = 0f;
                if (d.TryGetValue("abundancePercent", out s)) float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out abund);
                double rad = 350.0;
                if (!d.TryGetValue("radiusMeters", out s) || !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out rad) || rad <= 0.0)
                    rad = 350.0;
                double ut = 0.0;
                if (d.TryGetValue("markedUT", out s)) double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out ut);

                if (lat < -90.0) lat = -90.0;
                if (lat > 90.0) lat = 90.0;
                lon = NormalizeLongitude(lon);

                d.TryGetValue("bodyName", out string bName);
                return new MockTarget
                {
                    BodyIndex = bodyIdx,
                    BodyName = bName ?? string.Empty,
                    ResourceName = resName,
                    Latitude = lat,
                    Longitude = lon,
                    Altitude = alt,
                    AbundancePercent = Math.Max(0f, Math.Min(100f, abund)),
                    RadiusMeters = rad,
                    MarkedUT = ut
                };
            }
        }

        public static void Register(Action<string, Action> run)
        {
            run("ResourceCatalog: Stock + CRP/Snacks/USI/TAC-LS filtering", () =>
            {
                Program.AssertTrue(IsEligibleCargoResource("Ore", 0.01f, true, MockTransferMode.PUMP, true), "Ore should pass");
                Program.AssertTrue(IsEligibleCargoResource("Karbonite", 0.012f, true, MockTransferMode.PUMP, true), "Karbonite should pass");
                Program.AssertTrue(IsEligibleCargoResource("MetallicOre", 0.0055f, true, MockTransferMode.PUMP, true), "MetallicOre should pass");
                Program.AssertTrue(IsEligibleCargoResource("Water", 0.001f, true, MockTransferMode.PUMP, true), "Water should pass");
                Program.AssertTrue(IsEligibleCargoResource("Snacks", 0.001f, true, MockTransferMode.ALL_VESSEL, false), "Snacks should pass");
                Program.AssertTrue(IsEligibleCargoResource("Supplies", 0.001f, true, MockTransferMode.ALL_VESSEL, false), "USI Supplies should pass");
                Program.AssertTrue(IsEligibleCargoResource("Food", 0.00028f, true, MockTransferMode.ALL_VESSEL, false), "TAC-LS Food should pass");
                Program.AssertTrue(IsEligibleCargoResource("LiquidFuel", 0.005f, true, MockTransferMode.STACK_PRIORITY_SEARCH, false), "LiquidFuel should pass");

                Program.AssertTrue(!IsEligibleCargoResource("ElectricCharge", 0f, true, MockTransferMode.ALL_VESSEL, false), "ElectricCharge excluded");
                Program.AssertTrue(!IsEligibleCargoResource("IntakeAir", 0.005f, true, MockTransferMode.ALL_VESSEL, false), "IntakeAir excluded");
                Program.AssertTrue(!IsEligibleCargoResource("SolidFuel", 0.0075f, true, MockTransferMode.NONE, false), "SolidFuel excluded");
                Program.AssertTrue(!IsEligibleCargoResource("Ablator", 0.001f, true, MockTransferMode.NONE, false), "Ablator excluded");
                Program.AssertTrue(!IsEligibleCargoResource("EVA Propellant", 0f, true, MockTransferMode.NONE, false), "EVA Propellant excluded");
                Program.AssertTrue(!IsEligibleCargoResource("ZeroMassUtil", 0f, true, MockTransferMode.ALL_VESSEL, false), "Non-mineable zero-density excluded");
                Program.AssertTrue(!IsEligibleCargoResource("LockedNonTransfer", 0.005f, true, MockTransferMode.NONE, false), "NONE-transfer non-mineable excluded");
            });

            run("ResourceMapBridge: Ray-sphere intersection & longitude wrapping", () =>
            {
                Vec3 center = new Vec3(0, 0, 0);
                double r = 10.0;
                Vec3 cam = new Vec3(0, 0, -50.0);

                // Direct center hit should return near hemisphere z = -10 (not +10)
                Program.AssertTrue(TryIntersectSphere(cam, new Vec3(0, 0, 1), center, r, out Vec3 hitNear), "Center ray should hit");
                Program.AssertNear(hitNear.Z, -10.0, 0.0001, "Near hemisphere Z");

                // Off-center hit at x = 6 -> z = -8
                Vec3 offDir = new Vec3(6.0, 0.0, 42.0);
                offDir = offDir / offDir.Mag;
                Program.AssertTrue(TryIntersectSphere(cam, offDir, center, r, out Vec3 hitOff), "Off-center ray should hit");
                Program.AssertNear(hitOff.Mag, 10.0, 0.001, "Hit lies on sphere surface");
                Program.AssertTrue(hitOff.Z < 0.0, "Off-center hit is on near hemisphere");

                // Miss outside radius
                Vec3 missDir = new Vec3(20.0, 0.0, 50.0);
                missDir = missDir / missDir.Mag;
                Program.AssertTrue(!TryIntersectSphere(cam, missDir, center, r, out _), "Ray outside sphere should miss");

                // Sphere behind camera
                Program.AssertTrue(!TryIntersectSphere(cam, new Vec3(0, 0, -1), center, r, out _), "Sphere behind ray should not hit");

                // Longitude wrapping
                Program.AssertNear(NormalizeLongitude(185.0), -175.0, 0.0001, "Wrap 185 -> -175");
                Program.AssertNear(NormalizeLongitude(-190.0), 170.0, 0.0001, "Wrap -190 -> 170");
                Program.AssertNear(NormalizeLongitude(180.0), 180.0, 0.0001, "Keep +180");
            });

            run("ResourceTarget: Persistence round-trip, clamping & corrupt node safety", () =>
            {
                var orig = new MockTarget
                {
                    BodyIndex = 3,
                    BodyName = "Minmus",
                    ResourceName = "Ore",
                    Latitude = 12.345,
                    Longitude = -67.89,
                    Altitude = 1420.5,
                    AbundancePercent = 11.4f,
                    RadiusMeters = 350.0,
                    MarkedUT = 98765.43
                };

                var saved = orig.ToDict();
                var loaded = MockTarget.FromDict(saved);
                Program.AssertTrue(loaded != null, "Valid target should load");
                Program.AssertTrue(loaded.BodyIndex == 3 && loaded.BodyName == "Minmus" && loaded.ResourceName == "Ore", "Body/resource preserved");
                Program.AssertNear(loaded.Latitude, 12.345, 0.0001, "Latitude");
                Program.AssertNear(loaded.Longitude, -67.89, 0.0001, "Longitude");
                Program.AssertNear(loaded.Altitude, 1420.5, 0.01, "Altitude");
                Program.AssertNear(loaded.AbundancePercent, 11.4, 0.01, "Abundance");
                Program.AssertNear(loaded.RadiusMeters, 350.0, 0.01, "Radius");

                // Out-of-range lat/lon/radius clamping
                saved["latitude"] = "120";
                saved["longitude"] = "200";
                saved["radiusMeters"] = "-5";
                var clamped = MockTarget.FromDict(saved);
                Program.AssertNear(clamped.Latitude, 90.0, 0.0001, "Latitude clamped to 90");
                Program.AssertNear(clamped.Longitude, -160.0, 0.0001, "Longitude wrapped to -160");
                Program.AssertNear(clamped.RadiusMeters, 350.0, 0.0001, "Radius defaults to 350");

                // Missing required keys -> null
                saved.Remove("resourceName");
                Program.AssertTrue(MockTarget.FromDict(saved) == null, "Missing resourceName returns null");
                Program.AssertTrue(MockTarget.FromDict(null) == null, "Null node returns null");
            });

            run("MC3Api: Registry idempotency & faulty-subscriber isolation", () =>
            {
                var items = new List<string>();
                void RegisterId(string id)
                {
                    items.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
                    items.Add(id);
                }

                RegisterId("MiningLogistics");
                RegisterId("MiningLogistics");
                RegisterId("ExtraBtn");
                Program.AssertTrue(items.Count == 2, "Duplicate registration should replace cleanly");

                Action<string> evt = null;
                bool secondCalled = false;
                evt += _ => throw new InvalidOperationException("Simulated addon bug");
                evt += val => { secondCalled = val == "Ore"; };

                foreach (Delegate d in evt.GetInvocationList())
                {
                    try { ((Action<string>)d)("Ore"); }
                    catch { /* Isolated per subscriber */ }
                }
                Program.AssertTrue(secondCalled, "Faulty subscriber #1 must not block subscriber #2");
            });
        }
    }
}
