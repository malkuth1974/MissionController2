using System;
using System.Collections.Generic;

namespace MissionControllerEC.MCEParameters
{
    /// <summary>
    /// Pure-C# station metrics, net-delta evaluation, and dynamic expansion pricing helpers.
    /// Shared between <see cref="StationExpansionParameter"/> and offline SelfCheck unit tests.
    /// </summary>
    internal static class StationExpansionMath
    {
        internal struct StationMetrics
        {
            public int CrewSeats;
            public int SolarGenerators;
            public double EcCapacity;
            public int DockingPorts;
            public double FuelCapacity;
            public int SpecialtyCount;
        }

        internal struct ExpansionRequirements
        {
            public int CrewSeats;
            public int SolarGenerators;
            public int EcCapacity;
            public int DockingPorts;
            public int FuelCapacity;
            public int SpecialtyType; // 0=None, 1=ScienceLab, 2=IsruConverter, 3=CupolaObservation
        }

        internal static bool HasAnyRequirement(ExpansionRequirements req)
        {
            return req.CrewSeats > 0
                || req.SolarGenerators > 0
                || req.EcCapacity > 0
                || req.DockingPorts > 0
                || req.FuelCapacity > 0
                || req.SpecialtyType > 0;
        }

        internal static int CountActiveCategories(ExpansionRequirements req)
        {
            int count = 0;
            if (req.CrewSeats > 0) count++;
            if (req.SolarGenerators > 0) count++;
            if (req.EcCapacity > 0) count++;
            if (req.DockingPorts > 0) count++;
            if (req.FuelCapacity > 0) count++;
            if (req.SpecialtyType > 0) count++;
            return count;
        }

        /// <summary>
        /// Returns true when every requested expansion delta is satisfied by
        /// (CurrentStationTotal - BaselineSnapshot >= RequiredDelta).
        /// </summary>
        internal static bool IsExpansionComplete(StationMetrics baseline, StationMetrics current, ExpansionRequirements req)
        {
            if (!HasAnyRequirement(req))
                return false;

            if (req.CrewSeats > 0 && (current.CrewSeats - baseline.CrewSeats) < req.CrewSeats)
                return false;
            if (req.SolarGenerators > 0 && (current.SolarGenerators - baseline.SolarGenerators) < req.SolarGenerators)
                return false;
            if (req.EcCapacity > 0 && (current.EcCapacity - baseline.EcCapacity) < (req.EcCapacity - 0.5))
                return false;
            if (req.DockingPorts > 0 && (current.DockingPorts - baseline.DockingPorts) < req.DockingPorts)
                return false;
            if (req.FuelCapacity > 0 && (current.FuelCapacity - baseline.FuelCapacity) < (req.FuelCapacity - 0.5))
                return false;
            if (req.SpecialtyType > 0 && (current.SpecialtyCount - baseline.SpecialtyCount) < 1)
                return false;

            return true;
        }

        internal static string GetSpecialtyDisplayName(int specialtyType)
        {
            switch (specialtyType)
            {
                case 1: return "Science Lab";
                case 2: return "ISRU Converter";
                case 3: return "Cupola / Observation";
                default: return "None";
            }
        }

        internal static string BuildRequirementSummary(ExpansionRequirements req)
        {
            List<string> parts = new List<string>();
            if (req.CrewSeats > 0) parts.Add("+" + req.CrewSeats + " Crew Seats");
            if (req.SolarGenerators > 0) parts.Add("+" + req.SolarGenerators + " Power/Solar");
            if (req.EcCapacity > 0) parts.Add("+" + req.EcCapacity.ToString("N0") + " EC");
            if (req.DockingPorts > 0) parts.Add("+" + req.DockingPorts + " Docking Ports");
            if (req.FuelCapacity > 0) parts.Add("+" + req.FuelCapacity.ToString("N0") + " Fuel Cap");
            if (req.SpecialtyType > 0) parts.Add("+" + GetSpecialtyDisplayName(req.SpecialtyType));
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "No expansion modules configured";
        }

        internal static void ComputeExpansionEconomy(
            ExpansionRequirements req,
            float payMult,
            out double advance,
            out double completion,
            out double failure,
            out float minRep,
            out float maxRep)
        {
            double safePayMult = payMult > 0f ? payMult : 1f;
            double deltaFunds = 0.0;
            double deltaRep = 0.0;

            if (req.CrewSeats > 0)
            {
                deltaFunds += 4500.0 * req.CrewSeats;
                deltaRep += 1.5 * req.CrewSeats;
            }
            if (req.SolarGenerators > 0)
            {
                deltaFunds += 2500.0 * req.SolarGenerators;
                deltaRep += 0.5 * req.SolarGenerators;
            }
            if (req.EcCapacity > 0)
            {
                deltaFunds += 1500.0 * (req.EcCapacity / 1000.0);
            }
            if (req.DockingPorts > 0)
            {
                deltaFunds += 3000.0 * req.DockingPorts;
                deltaRep += 1.0 * req.DockingPorts;
            }
            if (req.FuelCapacity > 0)
            {
                deltaFunds += 2500.0 * (req.FuelCapacity / 1000.0);
            }
            if (req.SpecialtyType == 1 || req.SpecialtyType == 2)
            {
                deltaFunds += 12000.0;
                deltaRep += 4.0;
            }
            else if (req.SpecialtyType == 3)
            {
                deltaFunds += 7000.0;
                deltaRep += 2.0;
            }

            int activeCats = CountActiveCategories(req);
            double multiCatMult = 1.0 + 0.10 * Math.Max(0, activeCats - 1);

            completion = Math.Round((18000.0 + deltaFunds) * multiCatMult * safePayMult);
            advance = Math.Round(completion * 0.25);
            failure = Math.Round(completion * 0.80);

            minRep = (float)Math.Round(10.0 + deltaRep, 1);
            maxRep = (float)Math.Round(minRep * 1.5f, 1);
        }

        /// <summary>
        /// Returns true if a resource converter's output resource names include ElectricCharge
        /// (e.g. Fuel Cell), and false for non-power converters (e.g. ISRU Ore-to-Fuel).
        /// </summary>
        internal static bool ConverterOutputsElectricCharge(IEnumerable<string> outputResourceNames)
        {
            if (outputResourceNames == null)
                return false;

            foreach (string resourceName in outputResourceNames)
            {
                if (string.Equals(resourceName, "ElectricCharge", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Returns true if a resource converter outputs at least one non-ElectricCharge resource
        /// (e.g. LiquidFuel, Oxidizer, MonoPropellant), excluding ElectricCharge-only Fuel Cells.
        /// </summary>
        internal static bool ConverterOutputsNonElectricResource(IEnumerable<string> outputResourceNames)
        {
            if (outputResourceNames == null)
                return false;

            foreach (string resourceName in outputResourceNames)
            {
                if (!string.IsNullOrWhiteSpace(resourceName) &&
                    !string.Equals(resourceName.Trim(), "ElectricCharge", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Returns true when a part name identifies a stock or modded Fuel Cell power generator
        /// rather than an ISRU resource refinery.
        /// </summary>
        internal static bool IsFuelCellPartName(string partName)
        {
            if (string.IsNullOrWhiteSpace(partName))
                return false;

            return string.Equals(partName, "FuelCell", StringComparison.OrdinalIgnoreCase)
                || string.Equals(partName, "FuelCellArray", StringComparison.OrdinalIgnoreCase)
                || partName.IndexOf("fuelcell", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Returns true when a part represents a Cupola or crewed Observation module,
        /// avoiding false matches on unmanned probe cores carrying ModuleKerbNetAccess.
        /// </summary>
        internal static bool IsCupolaOrObservationPart(string partName, string partTitle, int crewCapacity)
        {
            bool hasCupola = (!string.IsNullOrEmpty(partName) && partName.IndexOf("cupola", StringComparison.OrdinalIgnoreCase) >= 0)
                || (!string.IsNullOrEmpty(partTitle) && partTitle.IndexOf("cupola", StringComparison.OrdinalIgnoreCase) >= 0);
            if (hasCupola)
                return true;

            if (crewCapacity <= 0)
                return false;

            return (!string.IsNullOrEmpty(partName)
                    && (partName.IndexOf("observation", StringComparison.OrdinalIgnoreCase) >= 0
                        || partName.IndexOf("observatory", StringComparison.OrdinalIgnoreCase) >= 0))
                || (!string.IsNullOrEmpty(partTitle)
                    && (partTitle.IndexOf("observation", StringComparison.OrdinalIgnoreCase) >= 0
                        || partTitle.IndexOf("observatory", StringComparison.OrdinalIgnoreCase) >= 0));
        }
    }
}
