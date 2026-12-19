using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionControllerEC
{
    public static class SaveInfo
    {
        public static bool GUIEnabled;

        public static bool SatContractReady = false;

        public static bool ComSatContractOn = false;
        public static double comSatmaxOrbital = 100000;
        public static double comSatminOrbital = 0;
        public static string ComSatContractName = "Custom ComSat Deployment";
        public static int comSatBodyName = 1;
        // Optional Constellation Phasing settings for ComSat Network contracts.
        public static bool comSatUsePhase = false;
        public static uint comSatAnchorPersistentId = 0;
        public static string comSatAnchorName = "None Loaded";
        public static double comSatPhaseDeg = 180.0;

        public static bool supplyContractOn = false;
        public static int SupplyBodyIDX = 1;
        public static string SupplyVesName = "None Loaded";
        public static string SupplyVesId = "None Loaded";
        public static string ResourceName = "LiquidFuel";
        public static string SupplyContractName = "Station Resupply Mission";
        public static double supplyAmount = 500;

        public enum CrewTransferMode
        {
            RoundTrip = 0,
            OneWayDelivery = 1,
            CrewRotation = 2
        }

        public static string crewVesName = "none";
        public static string crewVesid = "none";
        public static int crewBodyIDX = 1;
        public static bool crewContractOn = false;
        public static CrewTransferMode crewTransferMode = CrewTransferMode.RoundTrip;
        public static int crewAmount = 1;
        public static double crewTime = 21600;
        public static double sattime = 0;
        public static string crewTransferName = "Station Crew Rotation";
        public static int transferTouristAmount = 0;
        public static bool transferTouristTrue = false;
        public static string TransferCrewDesc = "Launch a crew vehicle to dock with the target station or base and complete the scheduled rotation.";

        public static string LandingOrbitName = "Custom Exploration Mission";
        public static string LandingOrbitDesc = "Fly a crewed spacecraft to the target body and complete the designated orbital or landing objectives.";
        public static int LandingOrbitIDX = 1;
        public static bool IsOrbitOrLanding = true;
        public static bool OrbitLandingOn = false;
        public static bool OrbitAllowCivs = false;
        public static int LandingOrbitCrew = 1;
        public static int LandingOrbitCivilians = 0;

        public static string BuildSpaceStationName = "Orbital Station Construction";
        public static int BuildSpaceStationIDX = 1;
        public static string BuildSpaceStationDesc = "Construct and place a new space station into orbit around the target body with sufficient crew capacity.";
        public static bool BuildSpaceStationOn = false;
        public static int BuildSpaceStationCrewAmount = 4;

        public enum StationSpecialtyType
        {
            None = 0,
            ScienceLab = 1,
            IsruConverter = 2,
            CupolaObservation = 3
        }

        public static bool BuildStationExpandMode = false;
        public static string BuildStationTargetVesselId = string.Empty;
        public static string BuildStationTargetVesselName = "None Selected";
        public static int BuildStationExpandCrewSeats = 2;
        public static int BuildStationExpandSolarCount = 0;
        public static int BuildStationExpandEcCapacity = 0;
        public static int BuildStationExpandDockingPorts = 1;
        public static int BuildStationExpandFuelCapacity = 0;
        public static StationSpecialtyType BuildStationExpandSpecialty = StationSpecialtyType.None;

        public static bool SampleReturnOn = false;
        public static bool SampleReturnAutomated = false;
        public static int SampleReturnBodyIDX = 2;
        public static int SampleReturnCrew = 1;
        public static string SampleReturnName = "Mun Sample Return";
        public static string SampleReturnDesc = "Land on the target body, collect a surface sample or science experiment, and return safely to Kerbin.";

        // MC3-REVIEW: Modular Custom Mission configuration fields (stored in SaveInfo before bid generation).
        public enum ModularMissionMode
        {
            Orbit = 0,
            Landing = 1,
            LandingAndReturn = 2,
            Flyby = 3
        }

        public enum ModularScienceType
        {
            None = 0,
            OrbitalIonization = 1,
            LanderMassSpec = 2,
            SurfaceSample = 3,
            StockScience = 4
        }

        public enum ModularCrewMode
        {
            Any = 0,
            UncrewedProbe = 1,
            Crewed = 2,
            Tourists = 3
        }

        public static bool ModularMissionOn = false;
        public static int ModularMissionBodyIDX = 2;
        public static ModularMissionMode ModularMode = ModularMissionMode.Orbit;
        public static double ModularAltMeters = 120000.0;
        public static double ModularIncDeg = 0.0;
        public static bool ModularUseOrbitHold = true;
        public static double ModularOrbitHoldSeconds = 21600.0;
        public static bool ModularUseSatSpec = false;
        public static string ModularSatType = "Communication";
        public static float ModularSatFreq = 100.0f;
        public static ModularScienceType ModularScience = ModularScienceType.None;
        public static double ModularScienceSeconds = 3600.0;
        public static ModularCrewMode ModularCrew = ModularCrewMode.Any;
        public static int ModularCrewCount = 1;
        // Note: Found it limiting that you couldn't select more than one crew/passenger type at once, so Tourists
        // is now independent from Crewed. Future idea: expand this to specific crew traits (Pilots, Scientists, Engineers).
        public static bool ModularUseTourists = false;
        public static int ModularTouristCount = 1;
        public static bool ModularRepairBonus = false;
        public static bool ModularPlantFlag = false;
        // Adds a "Land & Recover on Kerbin" objective to non-home Flyby, Orbit, or Landing missions.
        public static bool ModularReturnHome = false;
        public static bool ModularUseDocking = false;
        public static bool ModularDockTwoLaunch = false;
        public static string ModularDockVesselId = string.Empty;
        public static string ModularDockVesselName = "None Loaded";
        // Targets an existing orbiting vessel for a stock KSP 1.11+ EVA part-attachment objective.
        public static bool ModularUseEvaAttach = false;
        public static uint ModularEvaVesselPersistentId = 0;
        public static string ModularEvaVesselName = "None Loaded";
        public static string ModularEvaPartName = "solarPanels5";
        // Targets an existing circular Probe/Relay for Constellation Phasing (Stage 1: 15-min lock).
        public static bool ModularUsePhase = false;
        public static uint ModularPhaseAnchorPersistentId = 0;
        public static string ModularPhaseAnchorName = "None Loaded";
        public static double ModularPhaseDeg = 180.0;
        public static bool ModularTightOrbit = false;
        public static bool ModularRushDeadline = false;
        public static bool ModularOverCapacityBonus = false;
        public static string ModularMissionName = "Mun Modular Mission";
        public static string ModularMissionDesc = "Complete a custom multi-objective mission around the target body.";

        public static bool RepairContractGeneratedOn = false;
        public static bool RepairStationContractGeneratedOn = false;
        public static int SatelliteTypeChoice = 0;

        public static bool spResourceSet = false;

        public static string SatelliteContractType = "none";
        public static float SatelliteContractFrequency = -1;
        public static float SatelliteContractModule = 0;
        public static double SavedRoverLat = 0;
        public static double savedRoverLong = 0;
        public static bool RoverLanded = false;
        public static string RoverName = "Rover Name";
        public static int RoverBody = 6;
        public static string SatelliteConDesc = "Deploy a communications satellite into the requested orbit and inclination.";
        public static string ResourceTransferConDesc = "Deliver the requested propellant or life-support resources to the target station or base.";

        public static List<string> TourisNames = new List<string>();
        public static List<string> TourisNames2 = new List<string>();

        public static System.Random rnd = new System.Random();

        private static readonly HashSet<string> PlaceholderValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "",
            "None",
            "none",
            "uninitialized",
            "uninitialized.",
            "Place Contract Description Here",
            "Place Contract Name Here",
            "Fill In Name Of Station",
            "Description of Mission",
            "Place Title Here",
            "Title Here",
            "Place Description Here"
        };

        public static bool IsMissingText(string value)
        {
            return string.IsNullOrEmpty(value) || PlaceholderValues.Contains(value.Trim());
        }

        public static bool ComSatValid
        {
            get { return !string.IsNullOrWhiteSpace(ComSatContractName) && !string.IsNullOrWhiteSpace(SatelliteConDesc); }
        }

        public static bool LandingOrbitValid
        {
            get { return !string.IsNullOrWhiteSpace(LandingOrbitName) && !string.IsNullOrWhiteSpace(LandingOrbitDesc); }
        }

        public static bool HasAnyStationExpansionDelta()
        {
            return BuildStationExpandCrewSeats > 0
                || BuildStationExpandSolarCount > 0
                || BuildStationExpandEcCapacity > 0
                || BuildStationExpandDockingPorts > 0
                || BuildStationExpandFuelCapacity > 0
                || BuildStationExpandSpecialty != StationSpecialtyType.None;
        }

        public static bool BuildSpaceStationValid
        {
            get
            {
                if (string.IsNullOrWhiteSpace(BuildSpaceStationName) || string.IsNullOrWhiteSpace(BuildSpaceStationDesc))
                    return false;
                if (BuildStationExpandMode)
                    return !string.IsNullOrEmpty(BuildStationTargetVesselId) && HasAnyStationExpansionDelta();
                return true;
            }
        }

        public static bool SampleReturnValid
        {
            get
            {
                CelestialBody body = Tools.GetSafeBody(SampleReturnBodyIDX);
                CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
                return !string.IsNullOrWhiteSpace(SampleReturnName)
                    && !string.IsNullOrWhiteSpace(SampleReturnDesc)
                    && body != null
                    && body != home
                    && body.hasSolidSurface
                    && !body.isStar;
            }
        }

        public static bool ResourceSupplyValid
        {
            get
            {
                return !string.IsNullOrWhiteSpace(SupplyContractName)
                    && !string.IsNullOrWhiteSpace(ResourceTransferConDesc)
                    && !string.IsNullOrWhiteSpace(SupplyVesId)
                    && SupplyVesId != "None Loaded"
                    && SupplyVesId != "none"
                    && supplyAmount >= 1;
            }
        }

        public static bool CrewTransferValid
        {
            get
            {
                bool hasCrew = crewTransferMode == CrewTransferMode.RoundTrip
                    ? (crewAmount > 0 || (transferTouristTrue && transferTouristAmount > 0))
                    : crewAmount >= 1;

                return !string.IsNullOrWhiteSpace(crewTransferName)
                    && !string.IsNullOrWhiteSpace(TransferCrewDesc)
                    && !string.IsNullOrWhiteSpace(crewVesid)
                    && crewVesid != "none"
                    && hasCrew;
            }
        }

        public static void EnsureComSatDefaults()
        {
            comSatBodyName = Tools.GetSafeBodyIndex(comSatBodyName);
            CelestialBody body = Tools.GetSafeBody(comSatBodyName);
            double minHeight = (body != null ? body.atmosphereDepth : 70000) + 1000;
            if (comSatmaxOrbital < minHeight)
                comSatmaxOrbital = minHeight + 29000;
            comSatminOrbital = comSatUsePhase
                ? Math.Max(-180, Math.Min(180, comSatminOrbital))
                : Math.Max(-90, Math.Min(90, comSatminOrbital));

            if (IsMissingText(ComSatContractName))
                ComSatContractName = (body != null ? body.bodyName + " " : "") + "ComSat Deployment";
            if (IsMissingText(SatelliteConDesc))
                SatelliteConDesc = "Deploy a communications satellite into the specified orbit around " + (body != null ? body.bodyName : "the target body") + ".";
        }

        public static void ResetComSatDefaults()
        {
            ComSatContractOn = false;
            comSatBodyName = Planetarium.fetch != null ? Planetarium.fetch.Home.flightGlobalsIndex : 1;
            CelestialBody body = Tools.GetSafeBody(comSatBodyName);
            comSatmaxOrbital = (body != null ? body.atmosphereDepth : 70000) + 30000;
            comSatminOrbital = 0;
            comSatUsePhase = false;
            comSatAnchorPersistentId = 0;
            comSatAnchorName = "None Loaded";
            comSatPhaseDeg = 180.0;
            ComSatContractName = (body != null ? body.bodyName + " " : "") + "ComSat Deployment";
            SatelliteConDesc = "Deploy a communications satellite into the specified orbit around " + (body != null ? body.bodyName : "the target body") + ".";
        }

        public static void EnsureLandingOrbitDefaults()
        {
            LandingOrbitIDX = Tools.GetSafeBodyIndex(LandingOrbitIDX);
            CelestialBody body = Tools.GetSafeBody(LandingOrbitIDX);
            LandingOrbitCivilians = Math.Max(0, Math.Min(6, LandingOrbitCivilians));
            LandingOrbitCrew = OrbitAllowCivs && LandingOrbitCivilians > 0
                ? Math.Max(0, LandingOrbitCrew)
                : Math.Max(1, LandingOrbitCrew);

            if (IsMissingText(LandingOrbitName))
                LandingOrbitName = (body != null ? body.bodyName + " " : "") + (IsOrbitOrLanding ? "Orbital Expedition" : "Surface Landing");
            if (IsMissingText(LandingOrbitDesc))
                LandingOrbitDesc = "Send a crewed vessel to " + (body != null ? body.bodyName : "the target body") + " and complete the mission objectives.";
        }

        public static void ResetLandingOrbitDefaults()
        {
            OrbitLandingOn = false;
            LandingOrbitIDX = Planetarium.fetch != null ? Planetarium.fetch.Home.flightGlobalsIndex : 1;
            IsOrbitOrLanding = true;
            OrbitAllowCivs = false;
            LandingOrbitCrew = 1;
            LandingOrbitCivilians = 0;
            CelestialBody body = Tools.GetSafeBody(LandingOrbitIDX);
            LandingOrbitName = (body != null ? body.bodyName + " " : "") + "Orbital Expedition";
            LandingOrbitDesc = "Send a crewed vessel to " + (body != null ? body.bodyName : "the target body") + " and complete the mission objectives.";
        }

        public static void EnsureBuildSpaceStationDefaults()
        {
            BuildSpaceStationIDX = Tools.GetSafeBodyIndex(BuildSpaceStationIDX);
            CelestialBody body = Tools.GetSafeBody(BuildSpaceStationIDX);
            BuildSpaceStationCrewAmount = Math.Max(1, BuildSpaceStationCrewAmount);
            BuildStationExpandCrewSeats = Math.Max(0, Math.Min(16, BuildStationExpandCrewSeats));
            BuildStationExpandSolarCount = Math.Max(0, Math.Min(12, BuildStationExpandSolarCount));
            BuildStationExpandEcCapacity = Math.Max(0, BuildStationExpandEcCapacity);
            BuildStationExpandDockingPorts = Math.Max(0, Math.Min(8, BuildStationExpandDockingPorts));
            BuildStationExpandFuelCapacity = Math.Max(0, BuildStationExpandFuelCapacity);
            int specInt = (int)BuildStationExpandSpecialty;
            if (specInt < 0 || specInt > 3)
                BuildStationExpandSpecialty = StationSpecialtyType.None;
            if (BuildStationTargetVesselId == null)
                BuildStationTargetVesselId = string.Empty;
            if (string.IsNullOrEmpty(BuildStationTargetVesselName))
                BuildStationTargetVesselName = "None Selected";

            if (IsMissingText(BuildSpaceStationName))
                BuildSpaceStationName = (body != null ? body.bodyName + " " : "") + (BuildStationExpandMode ? "Station Expansion" : "Orbital Station");
            if (IsMissingText(BuildSpaceStationDesc))
            {
                BuildSpaceStationDesc = BuildStationExpandMode
                    ? "Launch and dock expansion modules to upgrade the target station."
                    : "Launch and place a new space station around " + (body != null ? body.bodyName : "the target body") + ".";
            }
        }

        public static void ResetBuildSpaceStationDefaults()
        {
            BuildSpaceStationOn = false;
            BuildSpaceStationIDX = Planetarium.fetch != null ? Planetarium.fetch.Home.flightGlobalsIndex : 1;
            BuildSpaceStationCrewAmount = 4;
            BuildStationExpandMode = false;
            BuildStationTargetVesselId = string.Empty;
            BuildStationTargetVesselName = "None Selected";
            BuildStationExpandCrewSeats = 2;
            BuildStationExpandSolarCount = 0;
            BuildStationExpandEcCapacity = 0;
            BuildStationExpandDockingPorts = 1;
            BuildStationExpandFuelCapacity = 0;
            BuildStationExpandSpecialty = StationSpecialtyType.None;
            CelestialBody body = Tools.GetSafeBody(BuildSpaceStationIDX);
            BuildSpaceStationName = (body != null ? body.bodyName + " " : "") + "Orbital Station";
            BuildSpaceStationDesc = "Launch and place a new space station around " + (body != null ? body.bodyName : "the target body") + ".";
        }

        public static void EnsureCrewTransferDefaults()
        {
            int modeInt = (int)crewTransferMode;
            if (modeInt < 0 || modeInt > 2)
                crewTransferMode = CrewTransferMode.RoundTrip;

            crewBodyIDX = Tools.GetSafeBodyIndex(crewBodyIDX);
            crewTime = Math.Max(0, crewTime);
            transferTouristAmount = Math.Max(0, Math.Min(6, transferTouristAmount));
            crewAmount = (crewTransferMode == CrewTransferMode.RoundTrip && transferTouristTrue && transferTouristAmount > 0)
                ? Math.Max(0, crewAmount)
                : Math.Max(1, crewAmount);

            if (IsMissingText(crewTransferName) || string.Equals(crewTransferName, "crew transfer", StringComparison.OrdinalIgnoreCase))
                crewTransferName = "Station Crew Rotation";
            if (IsMissingText(TransferCrewDesc))
                TransferCrewDesc = "Launch a crew transfer mission to dock with the selected station or base.";
        }

        public static void ResetCrewTransferDefaults()
        {
            crewContractOn = false;
            crewTransferMode = CrewTransferMode.RoundTrip;
            crewAmount = 1;
            crewTime = 21600;
            transferTouristTrue = false;
            transferTouristAmount = 0;
            crewTransferName = "Station Crew Rotation";
            TransferCrewDesc = "Launch a crew transfer mission to dock with the selected station or base.";
        }

        public static void EnsureResourceSupplyDefaults(string fallbackResource = "LiquidFuel")
        {
            SupplyBodyIDX = Tools.GetSafeBodyIndex(SupplyBodyIDX);
            supplyAmount = Math.Max(100, supplyAmount);
            if (IsMissingText(ResourceName) || ResourceName == "None Loaded")
                ResourceName = fallbackResource;
            if (IsMissingText(SupplyContractName))
                SupplyContractName = "Station Resupply Mission";
            if (IsMissingText(ResourceTransferConDesc))
                ResourceTransferConDesc = "Deliver the requested resources to the selected station or base.";
        }

        public static void ResetResourceSupplyDefaults(string defaultResource = "LiquidFuel")
        {
            supplyContractOn = false;
            ResourceName = defaultResource;
            supplyAmount = 500;
            SupplyContractName = "Station Resupply Mission";
            ResourceTransferConDesc = "Deliver the requested resources to the selected station or base.";
        }

        public static int GetFirstNonHomeSolidBodyIndex()
        {
            if (FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0)
                return 2;

            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            if (home != null && home.orbitingBodies != null)
            {
                for (int i = 0; i < home.orbitingBodies.Count; i++)
                {
                    CelestialBody moon = home.orbitingBodies[i];
                    if (moon != null && moon.hasSolidSurface && !moon.isStar)
                        return moon.flightGlobalsIndex;
                }
            }

            for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
            {
                CelestialBody b = FlightGlobals.Bodies[i];
                if (b != null && b != home && !b.isStar && b.hasSolidSurface)
                    return b.flightGlobalsIndex;
            }

            return Tools.GetSafeBodyIndex(2);
        }

        public static void EnsureSampleReturnDefaults()
        {
            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            SampleReturnBodyIDX = Tools.GetSafeBodyIndex(SampleReturnBodyIDX);
            CelestialBody body = Tools.GetSafeBody(SampleReturnBodyIDX);
            if (body == null || body == home || !body.hasSolidSurface || body.isStar)
            {
                SampleReturnBodyIDX = GetFirstNonHomeSolidBodyIndex();
                body = Tools.GetSafeBody(SampleReturnBodyIDX);
            }

            SampleReturnCrew = SampleReturnAutomated ? 0 : Math.Max(1, SampleReturnCrew);
            if (IsMissingText(SampleReturnName))
                SampleReturnName = (body != null ? body.bodyName + " " : "") + (SampleReturnAutomated ? "Automated Sample Return" : "Sample Return");
            if (IsMissingText(SampleReturnDesc))
            {
                string modeText = SampleReturnAutomated ? "an uncrewed automated probe" : "a crewed lander";
                SampleReturnDesc = "Land " + modeText + " on " + (body != null ? body.bodyName : "the target body") +
                    ", gather surface science/samples, and return safely to " + (home != null ? home.bodyName : "Kerbin") + ".";
            }
        }

        public static void ResetSampleReturnDefaults()
        {
            SampleReturnOn = false;
            SampleReturnAutomated = false;
            SampleReturnCrew = 1;
            SampleReturnBodyIDX = GetFirstNonHomeSolidBodyIndex();
            CelestialBody body = Tools.GetSafeBody(SampleReturnBodyIDX);
            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            SampleReturnName = (body != null ? body.bodyName + " " : "") + "Sample Return";
            SampleReturnDesc = "Land a crewed lander on " + (body != null ? body.bodyName : "the target body") +
                ", gather surface science/samples, and return safely to " + (home != null ? home.bodyName : "Kerbin") + ".";
        }

        public static int GetModularObjectiveCount()
        {
            int count = 0;
            if (ModularUseOrbitHold) count++;
            if (ModularUseSatSpec) count++;
            if (ModularScience != ModularScienceType.None) count++;
            if (ModularCrew != ModularCrewMode.Any) count++;
            if (ModularUseTourists) count++;
            if (ModularRepairBonus) count++;
            if (ModularPlantFlag) count++;
            if (ModularReturnHome) count++;
            if (ModularUseDocking) count++;
            if (ModularUseEvaAttach) count++;
            if (ModularUsePhase) count++;
            count += MC3Api.CountEnabledModularModules(Tools.GetSafeBody(ModularMissionBodyIDX), ModularMode);
            return count;
        }

        public static bool ModularMissionValid
        {
            get
            {
                CelestialBody body = Tools.GetSafeBody(ModularMissionBodyIDX);
                if (body == null || string.IsNullOrWhiteSpace(ModularMissionName) || string.IsNullOrWhiteSpace(ModularMissionDesc))
                    return false;
                int objCount = GetModularObjectiveCount();
                if (objCount < 1 || objCount > 4)
                    return false;
                if (ModularMode == ModularMissionMode.Orbit &&
                    (ModularScience == ModularScienceType.LanderMassSpec || ModularScience == ModularScienceType.SurfaceSample))
                    return false;
                if (ModularMode == ModularMissionMode.Flyby &&
                    (ModularUseOrbitHold || (ModularScience != ModularScienceType.None && ModularScience != ModularScienceType.StockScience)))
                    return false;
                if (ModularPlantFlag &&
                    (ModularMode == ModularMissionMode.Orbit || ModularMode == ModularMissionMode.Flyby ||
                     ModularCrew == ModularCrewMode.UncrewedProbe || body.isHomeWorld))
                    return false;
                if (ModularReturnHome && (ModularMode == ModularMissionMode.LandingAndReturn || body.isHomeWorld))
                    return false;
                if (ModularUseDocking && (ModularMode == ModularMissionMode.Flyby || !IsDockingPortUnlocked() || (!ModularDockTwoLaunch && string.IsNullOrEmpty(ModularDockVesselId))))
                    return false;
                if (ModularUseEvaAttach && (ModularMode == ModularMissionMode.Flyby || ModularCrew == ModularCrewMode.UncrewedProbe || ModularEvaVesselPersistentId == 0 || string.IsNullOrEmpty(ModularEvaPartName)))
                    return false;
                if (ModularUsePhase && (ModularMode != ModularMissionMode.Orbit || ModularPhaseAnchorPersistentId == 0))
                    return false;
                if (ModularScience == ModularScienceType.SurfaceSample && ModularMode != ModularMissionMode.LandingAndReturn)
                    return false;
                if (ModularScience == ModularScienceType.SurfaceSample && body.isHomeWorld)
                    return false;
                if ((ModularMode == ModularMissionMode.Landing || ModularMode == ModularMissionMode.LandingAndReturn) && !body.hasSolidSurface)
                    return false;
                if (!string.IsNullOrEmpty(MC3Api.ValidateEnabledModularModules(body, ModularMode)))
                    return false;
                return true;
            }
        }

        // MC3-REVIEW: Checks R&D for any unlocked ModuleDockingNode part (supports stock Miniaturization + modded ports).
        internal static bool IsDockingPortUnlocked()
        {
            return IsPartModuleUnlocked<ModuleDockingNode>();
        }

        // MC3-REVIEW: Checks R&D for any unlocked RCS thruster (ModuleRCS / ModuleRCSFX) for docking warning tips.
        internal static bool IsRcsUnlocked()
        {
            return IsPartModuleUnlocked<ModuleRCS>();
        }

        private static bool IsPartModuleUnlocked<T>() where T : PartModule
        {
            if (ResearchAndDevelopment.Instance == null || PartLoader.LoadedPartsList == null)
                return true;

            for (int i = 0; i < PartLoader.LoadedPartsList.Count; i++)
            {
                AvailablePart ap = PartLoader.LoadedPartsList[i];
                if (ap != null && ap.partPrefab != null &&
                    ap.partPrefab.FindModuleImplementing<T>() != null &&
                    ResearchAndDevelopment.PartTechAvailable(ap))
                {
                    return true;
                }
            }
            return false;
        }

        public static void EnsureModularMissionDefaults()
        {
            ModularMissionBodyIDX = Tools.GetSafeBodyIndex(ModularMissionBodyIDX);
            CelestialBody body = Tools.GetSafeBody(ModularMissionBodyIDX);
            double minAlt = (body != null && body.atmosphere ? body.atmosphereDepth : 25000.0) + 10000.0;
            if (ModularAltMeters < minAlt)
                ModularAltMeters = minAlt;
            ModularIncDeg = ModularUsePhase
                ? Math.Max(0.0, Math.Min(180.0, ModularIncDeg))
                : Math.Max(0.0, Math.Min(90.0, ModularIncDeg));
            ModularOrbitHoldSeconds = Math.Max(60.0, ModularOrbitHoldSeconds);
            ModularScienceSeconds = Math.Max(60.0, ModularScienceSeconds);
            if (ModularCrew == ModularCrewMode.Tourists)
            {
                ModularCrew = ModularCrewMode.Any;
                ModularUseTourists = true;
                ModularTouristCount = ModularCrewCount;
            }
            ModularCrewCount = Math.Max(1, Math.Min(6, ModularCrewCount));
            ModularTouristCount = Math.Max(1, Math.Min(6, ModularTouristCount));
            if (string.IsNullOrWhiteSpace(ModularSatType))
                ModularSatType = "Communication";
            ModularSatFreq = Math.Max(1.0f, Math.Min(999.9f, ModularSatFreq));

            if (IsMissingText(ModularMissionName))
                ModularMissionName = (body != null ? body.bodyName + " " : "") + "Modular Mission";
            if (IsMissingText(ModularMissionDesc))
                ModularMissionDesc = "Complete the selected custom mission objectives at " + (body != null ? body.bodyName : "the target body") + ".";
        }

        public static void ResetModularMissionDefaults()
        {
            ModularMissionOn = false;
            ModularMissionBodyIDX = Tools.GetSafeBodyIndex(2);
            ModularMode = ModularMissionMode.Orbit;
            ModularAltMeters = 120000.0;
            ModularIncDeg = 0.0;
            ModularUseOrbitHold = true;
            ModularOrbitHoldSeconds = 21600.0;
            ModularUseSatSpec = false;
            ModularSatType = "Communication";
            ModularSatFreq = 100.0f;
            ModularScience = ModularScienceType.None;
            ModularScienceSeconds = 3600.0;
            ModularCrew = ModularCrewMode.Any;
            ModularCrewCount = 1;
            ModularUseTourists = false;
            ModularTouristCount = 1;
            ModularRepairBonus = false;
            ModularPlantFlag = false;
            ModularReturnHome = false;
            ModularUseDocking = false;
            ModularDockTwoLaunch = false;
            ModularDockVesselId = string.Empty;
            ModularDockVesselName = "None Loaded";
            ModularUseEvaAttach = false;
            ModularEvaVesselPersistentId = 0;
            ModularEvaVesselName = "None Loaded";
            ModularEvaPartName = "solarPanels5";
            ModularUsePhase = false;
            ModularPhaseAnchorPersistentId = 0;
            ModularPhaseAnchorName = "None Loaded";
            ModularPhaseDeg = 180.0;
            ModularTightOrbit = false;
            ModularRushDeadline = false;
            ModularOverCapacityBonus = false;
            MC3Api.ResetModularModules();
            CelestialBody body = Tools.GetSafeBody(ModularMissionBodyIDX);
            ModularMissionName = (body != null ? body.bodyName + " " : "") + "Modular Mission";
            ModularMissionDesc = "Complete the selected custom mission objectives at " + (body != null ? body.bodyName : "the target body") + ".";
            EnsureModularMissionDefaults();
        }

        public static void InitSaveInfo()
        {
            ResetComSatDefaults();
            ResetLandingOrbitDefaults();
            ResetBuildSpaceStationDefaults();
            ResetCrewTransferDefaults();
            ResetResourceSupplyDefaults();
            ResetSampleReturnDefaults();
            ResetModularMissionDefaults();
        }
    }
}
