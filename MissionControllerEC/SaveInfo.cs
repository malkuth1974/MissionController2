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

        public static bool supplyContractOn = false;
        public static int SupplyBodyIDX = 1;
        public static string SupplyVesName = "None Loaded";
        public static string SupplyVesId = "None Loaded";
        public static string ResourceName = "LiquidFuel";
        public static string SupplyContractName = "Station Resupply Mission";
        public static double supplyAmount = 500;

        public static string crewVesName = "none";
        public static string crewVesid = "none";
        public static int crewBodyIDX = 1;
        public static bool crewContractOn = false;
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

        public static bool SampleReturnOn = false;
        public static bool SampleReturnAutomated = false;
        public static int SampleReturnBodyIDX = 2;
        public static int SampleReturnCrew = 1;
        public static string SampleReturnName = "Mun Sample Return";
        public static string SampleReturnDesc = "Land on the target body, collect a surface sample or science experiment, and return safely to Kerbin.";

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

        public static bool BuildSpaceStationValid
        {
            get { return !string.IsNullOrWhiteSpace(BuildSpaceStationName) && !string.IsNullOrWhiteSpace(BuildSpaceStationDesc); }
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
                return !string.IsNullOrWhiteSpace(crewTransferName)
                    && !string.IsNullOrWhiteSpace(TransferCrewDesc)
                    && !string.IsNullOrWhiteSpace(crewVesid)
                    && crewVesid != "none"
                    && (crewAmount > 0 || (transferTouristTrue && transferTouristAmount > 0));
            }
        }

        public static void EnsureComSatDefaults()
        {
            comSatBodyName = Tools.GetSafeBodyIndex(comSatBodyName);
            CelestialBody body = Tools.GetSafeBody(comSatBodyName);
            double minHeight = (body != null ? body.atmosphereDepth : 70000) + 1000;
            if (comSatmaxOrbital < minHeight)
                comSatmaxOrbital = minHeight + 29000;
            comSatminOrbital = Math.Max(-90, Math.Min(90, comSatminOrbital));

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

            if (IsMissingText(BuildSpaceStationName))
                BuildSpaceStationName = (body != null ? body.bodyName + " " : "") + "Orbital Station";
            if (IsMissingText(BuildSpaceStationDesc))
                BuildSpaceStationDesc = "Launch and place a new space station around " + (body != null ? body.bodyName : "the target body") + ".";
        }

        public static void ResetBuildSpaceStationDefaults()
        {
            BuildSpaceStationOn = false;
            BuildSpaceStationIDX = Planetarium.fetch != null ? Planetarium.fetch.Home.flightGlobalsIndex : 1;
            BuildSpaceStationCrewAmount = 4;
            CelestialBody body = Tools.GetSafeBody(BuildSpaceStationIDX);
            BuildSpaceStationName = (body != null ? body.bodyName + " " : "") + "Orbital Station";
            BuildSpaceStationDesc = "Launch and place a new space station around " + (body != null ? body.bodyName : "the target body") + ".";
        }

        public static void EnsureCrewTransferDefaults()
        {
            crewBodyIDX = Tools.GetSafeBodyIndex(crewBodyIDX);
            crewTime = Math.Max(0, crewTime);
            transferTouristAmount = Math.Max(0, Math.Min(6, transferTouristAmount));
            crewAmount = transferTouristTrue && transferTouristAmount > 0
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

        public static void InitSaveInfo()
        {
            ResetComSatDefaults();
            ResetLandingOrbitDefaults();
            ResetBuildSpaceStationDefaults();
            ResetCrewTransferDefaults();
            ResetResourceSupplyDefaults();
            ResetSampleReturnDefaults();
        }
    }
}
