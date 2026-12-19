using System;
using MissionControllerEC.MCEParameters;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies Space Station Expansion (Add-On) net-delta evaluation, multi-launch incremental assembly,
    /// zero-delta rejection, and dynamic payout + multi-category multiplier math.
    /// </summary>
    internal static class StationExpansionTests
    {
        internal static void Register(Action<string, Action> run)
        {
            run("StationExpansion: Net-delta & multi-launch assembly", TestMultiLaunchNetDelta);
            run("StationExpansion: Dynamic payout & multi-category scaling", TestDynamicPayout);
            run("StationExpansion: Converter ElectricCharge power classification", TestConverterPowerClassification);
            run("StationExpansion: ISRU vs FuelCell & Cupola vs Probe classification", TestSpecialtyClassification);
        }

        private static void TestMultiLaunchNetDelta()
        {
            var baseline = new StationExpansionMath.StationMetrics
            {
                CrewSeats = 4,
                SolarGenerators = 2,
                EcCapacity = 1000.0,
                DockingPorts = 2,
                FuelCapacity = 500.0,
                SpecialtyCount = 0
            };

            var req = new StationExpansionMath.ExpansionRequirements
            {
                CrewSeats = 4,
                SolarGenerators = 2,
                EcCapacity = 2000,
                DockingPorts = 2,
                FuelCapacity = 1000,
                SpecialtyType = 1 // ScienceLab
            };

            // Zero requirement must never pass.
            Program.AssertTrue(
                !StationExpansionMath.IsExpansionComplete(baseline, baseline, new StationExpansionMath.ExpansionRequirements()),
                "Empty expansion requirements should return false");

            // Baseline alone cannot satisfy expansion.
            Program.AssertTrue(
                !StationExpansionMath.IsExpansionComplete(baseline, baseline, req),
                "Baseline alone should not satisfy expansion");

            // Launch 1: adds +4 seats, +1 docking port, +1000 EC (still missing solar, fuel, 2nd port, lab).
            var afterLaunch1 = new StationExpansionMath.StationMetrics
            {
                CrewSeats = 8,
                SolarGenerators = 2,
                EcCapacity = 2000.0,
                DockingPorts = 3,
                FuelCapacity = 500.0,
                SpecialtyCount = 0
            };
            Program.AssertTrue(
                !StationExpansionMath.IsExpansionComplete(baseline, afterLaunch1, req),
                "Partial Launch 1 should remain incomplete");

            // Launch 2: adds +2 solar, +1000 EC, +1 docking port, +1000 fuel, +1 Science Lab.
            var afterLaunch2 = new StationExpansionMath.StationMetrics
            {
                CrewSeats = 8,
                SolarGenerators = 4,
                EcCapacity = 3000.0,
                DockingPorts = 4,
                FuelCapacity = 1500.0,
                SpecialtyCount = 1
            };
            Program.AssertTrue(
                StationExpansionMath.IsExpansionComplete(baseline, afterLaunch2, req),
                "Combined Launch 1 + Launch 2 should complete expansion");
        }

        private static void TestDynamicPayout()
        {
            var singleCat = new StationExpansionMath.ExpansionRequirements
            {
                CrewSeats = 2
            };
            // 18000 + 2*4500 = 27000 * 1.0 = 27000
            StationExpansionMath.ComputeExpansionEconomy(
                singleCat, 1f, out double adv1, out double comp1, out double fail1, out float minRep1, out float maxRep1);
            Program.AssertNear(comp1, 27000.0, 0.5, "Single-category completion");
            Program.AssertNear(adv1, 6750.0, 0.5, "Single-category advance");
            Program.AssertNear(fail1, 21600.0, 0.5, "Single-category failure");
            Program.AssertNear(minRep1, 13.0, 0.1, "Single-category minRep");
            Program.AssertNear(maxRep1, 19.5, 0.1, "Single-category maxRep");

            var multiCat = new StationExpansionMath.ExpansionRequirements
            {
                CrewSeats = 2,      // +9000
                DockingPorts = 2,   // +6000
                SpecialtyType = 1   // +12000
            };
            // (18000 + 9000 + 6000 + 12000) = 45000 * (1 + 0.10 * 2) = 45000 * 1.2 = 54000
            StationExpansionMath.ComputeExpansionEconomy(
                multiCat, 1f, out double adv2, out double comp2, out double fail2, out float minRep2, out float maxRep2);
            Program.AssertNear(comp2, 54000.0, 0.5, "Multi-category completion");
            Program.AssertNear(adv2, 13500.0, 0.5, "Multi-category advance");
        }

        private static void TestConverterPowerClassification()
        {
            Program.AssertTrue(
                !StationExpansionMath.ConverterOutputsElectricCharge(new[] { "LiquidFuel", "Oxidizer" }),
                "ISRU Ore->Lf+Ox converter without ElectricCharge output should not count as power generator");
            Program.AssertTrue(
                !StationExpansionMath.ConverterOutputsElectricCharge(new[] { "MonoPropellant" }),
                "ISRU Ore->MonoPropellant converter should not count as power generator");
            Program.AssertTrue(
                !StationExpansionMath.ConverterOutputsElectricCharge(null),
                "Null converter output list should return false");
            Program.AssertTrue(
                StationExpansionMath.ConverterOutputsElectricCharge(new[] { "ElectricCharge" }),
                "Fuel Cell converter with ElectricCharge output should count as power generator");
            Program.AssertTrue(
                StationExpansionMath.ConverterOutputsElectricCharge(new[] { "electriccharge", "Water" }),
                "Case-insensitive ElectricCharge output should count as power generator");
        }

        private static void TestSpecialtyClassification()
        {
            // ISRU specialty (type 2): exclude EC-only converters and FuelCell / FuelCellArray parts.
            Program.AssertTrue(
                !StationExpansionMath.ConverterOutputsNonElectricResource(new[] { "ElectricCharge" }),
                "ElectricCharge-only converter must not qualify as ISRU");
            Program.AssertTrue(
                !StationExpansionMath.ConverterOutputsNonElectricResource(null),
                "Null output list must not qualify as ISRU");
            Program.AssertTrue(
                StationExpansionMath.ConverterOutputsNonElectricResource(new[] { "LiquidFuel", "Oxidizer" }),
                "Ore->LF+Ox converter should qualify as ISRU");
            Program.AssertTrue(
                StationExpansionMath.ConverterOutputsNonElectricResource(new[] { "ElectricCharge", "MonoPropellant" }),
                "Converter outputting non-EC propellant should qualify as ISRU");
            Program.AssertTrue(
                StationExpansionMath.IsFuelCellPartName("FuelCell") && StationExpansionMath.IsFuelCellPartName("FuelCellArray"),
                "Stock FuelCell and FuelCellArray part names must be excluded from ISRU");
            Program.AssertTrue(
                !StationExpansionMath.IsFuelCellPartName("ISRU") && !StationExpansionMath.IsFuelCellPartName("MiniISRU"),
                "Stock ISRU parts must not be flagged as Fuel Cells");

            // Cupola / Observation specialty (type 3): match cupolas & crewed observation modules, reject probe cores.
            Program.AssertTrue(
                StationExpansionMath.IsCupolaOrObservationPart("cupola", "PPD-12 Cupola Module", 1),
                "Stock PPD-12 Cupola Module must match Cupola/Observation");
            Program.AssertTrue(
                StationExpansionMath.IsCupolaOrObservationPart("sspx-observation-25-1", "PXL-9 Observation Bay", 2),
                "Crewed modded observation bay must match Cupola/Observation");
            Program.AssertTrue(
                !StationExpansionMath.IsCupolaOrObservationPart("probeCoreOcto2_v2", "Probodobodyne OKTO2", 0),
                "Unmanned probe core must not match Cupola/Observation");
            Program.AssertTrue(
                !StationExpansionMath.IsCupolaOrObservationPart("probeStackLarge", "RC-L01 Remote Guidance Unit", 0),
                "Unmanned guidance unit must not match Cupola/Observation");
            Program.AssertTrue(
                !StationExpansionMath.IsCupolaOrObservationPart("OrbitalScanner", "M700 Survey Scanner", 0),
                "Unmanned orbital scanner must not match Cupola/Observation");
            Program.AssertTrue(
                !StationExpansionMath.IsCupolaOrObservationPart("unmannedObservatoryProbe", "Deep Space Observatory Telescope", 0),
                "Unmanned observation probe (crewCapacity=0) must not match Cupola/Observation");
        }
    }
}
