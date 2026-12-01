using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Contracts;
using Contracts.Parameters;
using KSP;
using KSP.Localization;
using KSPAchievements;
using MissionControllerEC.MCEParameters;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEContracts
{
    public class MCE_Rover_Contracts : Contract
    {
        private double RcLatitude = 0, RcLongitude = 0;
        public int totalContracts, TotalFinished;
        private string WheelModule = "ModuleWheelBase";
        CelestialBody targetBody;

        protected override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight) { return false; }
            if (!HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().MCERoverContracts)
            {
                return false;
            }

            totalContracts = ContractSystem.Instance.GetCurrentContracts<MCE_Rover_Contracts>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<MCE_Rover_Contracts>().Count();
            if (totalContracts >= 1)
            {
                return false;
            }

            targetBody = Tools.GetReachedSolidBody(Contract.GetBodies_Reached(true, false), preferNonHome: true);
            if (targetBody == null)
            {
                return false;
            }

            if (!Tools.FindDryLandingCoordinates(targetBody, out RcLatitude, out RcLongitude, 65.0))
            {
                return false;
            }

            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            this.AddParameter(new RoverLandingPositionCheck(targetBody, "Landing Zone", RcLongitude, RcLatitude, 5.0, true), null);
            this.AddParameter(new ModuleGoal(WheelModule, "Wheels", true), null);
            this.AddParameter(new GetCrewCount(0), null);
            base.SetExpiry(3f, 10f);
            base.SetDeadlineYears(3f, targetBody);
            base.SetFunds(25000f * payMult, 125000f * payMult, 125000f * payMult, targetBody);
            base.SetReputation(10, 20, targetBody);
            base.SetScience(2, targetBody);
            this.agent = Tools.GetMalkuthAgent() ?? this.agent;
            return true;
        }

        public override bool CanBeCancelled()
        {
            return true;
        }
        public override bool CanBeDeclined()
        {
            return true;
        }

        protected override string GetNotes()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return string.Format(
                CultureInfo.InvariantCulture,
                "Target Landing Zone on {0}: Lat {1:0.00}°, Lon {2:0.00}° (marked on map).",
                bodyName, RcLatitude, RcLongitude);
        }

        protected override string GetHashString()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return bodyName + " " + Localizer.Format("#autoLOC_MissionController2_1000180") + " - Total Done: " + TotalFinished + this.MissionSeed.ToString();		// #autoLOC_MissionController2_1000180 =  Land rover 
        }
        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return Localizer.Format("#autoLOC_MissionController2_1000181") + " " + bodyName + " " + Localizer.Format("#autoLOC_MissionController2_1000182");		// #autoLOC_MissionController2_1000181 = Launch Rover To 		// #autoLOC_MissionController2_1000182 =  And Land
        }
        protected override string GetDescription()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target world";
            return string.Format("Launch an uncrewed rover and touch down near the marked landing zone on {0}.", bodyName);
        }
        protected override string GetSynopsys()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            return string.Format(
                "Land an uncrewed wheeled rover within 5° of the landing marker on {0}. Once deployed, surface survey contracts can assign waypoints to your active rovers.",
                bodyName);
        }
        protected override string MessageCompleted()
        {
            SaveInfo.RoverLanded = true;
            SaveInfo.RoverName = FlightGlobals.ActiveVessel != null
                ? FlightGlobals.ActiveVessel.vesselName.Replace(" (unloaded)", "").Replace("(unloaded)", "")
                : "Rover";
            SaveInfo.SavedRoverLat = RcLatitude;
            SaveInfo.savedRoverLong = RcLongitude;
            if (targetBody != null)
                SaveInfo.RoverBody = targetBody.flightGlobalsIndex;

            string bodyName = targetBody != null ? targetBody.bodyName : "the surface";
            return "Nice landing on " + bodyName + "! Our science team is reviewing surface data and will send rover survey waypoint contracts in Mission Control soon.";
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "DunaTarget");
            Tools.ContractLoadCheck(node, ref RcLatitude, 0, RcLatitude, "RcLatitude");
            Tools.ContractLoadCheck(node, ref RcLongitude, 0, RcLongitude, "RcLongitude");
            Tools.ContractLoadCheck(node, ref WheelModule, "ModuleWheelBase", WheelModule, "WheelMod");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("DunaTarget", bodyID);
            node.AddValue("RcLatitude", RcLatitude);
            node.AddValue("RcLongitude", RcLongitude);
            node.AddValue("WheelMod", WheelModule);
        }

        public override bool MeetRequirements()
        {
            bool techUnlock = ResearchAndDevelopment.GetTechnologyState("fieldScience") == RDTech.State.Available;
            bool techUnlock2 = ResearchAndDevelopment.GetTechnologyState("electrics") == RDTech.State.Available;
            return techUnlock && techUnlock2;
        }
    }

    public class RoverContractsDrive : Contract
    {
        private double RcLatitude = 0;
        private double RcLongitude = 0;
        public int totalContracts;
        public int TotalFinished;
        private string WheelModule = "ModuleWheelBase";
        private string RoverName = "Rover";
        CelestialBody targetBody;

        private static bool VesselHasModule(Vessel v, string moduleName)
        {
            if (v == null || string.IsNullOrEmpty(moduleName))
                return false;

            if (v.loaded && v.Parts != null)
            {
                foreach (Part p in v.Parts)
                {
                    if (p == null || p.Modules == null) continue;
                    foreach (PartModule pm in p.Modules)
                    {
                        if (pm != null && pm.moduleName.Equals(moduleName, StringComparison.Ordinal))
                            return true;
                    }
                }
            }

            if (v.protoVessel != null && v.protoVessel.protoPartSnapshots != null)
            {
                foreach (ProtoPartSnapshot pps in v.protoVessel.protoPartSnapshots)
                {
                    if (pps == null || pps.modules == null) continue;
                    foreach (ProtoPartModuleSnapshot ppms in pps.modules)
                    {
                        if (ppms != null && ppms.moduleName.Equals(moduleName, StringComparison.Ordinal))
                            return true;
                    }
                }
            }

            return false;
        }

        private static List<Vessel> FindEligibleLandedRovers()
        {
            List<Vessel> results = new List<Vessel>();
            if (FlightGlobals.Vessels == null)
                return results;

            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            foreach (Vessel vs in FlightGlobals.Vessels)
            {
                if (vs == null || vs.mainBody == null || !vs.mainBody.hasSolidSurface)
                    continue;
                if (vs.situation != Vessel.Situations.LANDED)
                    continue;

                bool isExplicitRover = vs.vesselType == VesselType.Rover;
                bool isOffHomeWheeledProbe = home != null && !vs.mainBody.Equals(home) &&
                    vs.vesselType == VesselType.Probe && VesselHasModule(vs, "ModuleWheelBase");

                if (isExplicitRover || isOffHomeWheeledProbe)
                    results.Add(vs);
            }

            return results;
        }

        protected override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight) { return false; }
            if (!HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().MCERoverContracts)
            {
                return false;
            }

            totalContracts = ContractSystem.Instance.GetCurrentContracts<RoverContractsDrive>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<RoverContractsDrive>().Count();
            if (totalContracts >= 1)
            {
                return false;
            }

            List<Vessel> rovers = FindEligibleLandedRovers();
            if (rovers.Count == 0)
            {
                return false;
            }

            Vessel chosenRover = rovers[SaveInfo.rnd.Next(rovers.Count)];
            targetBody = chosenRover.mainBody;
            RoverName = chosenRover.vesselName.Replace(" (unloaded)", "").Replace("(unloaded)", "").Trim();
            if (string.IsNullOrEmpty(RoverName))
                RoverName = "Rover";

            if (!Tools.FindNearbyDryWaypoint(targetBody, chosenRover.latitude, chosenRover.longitude, 1.0, 4.0, out RcLatitude, out RcLongitude))
            {
                return false;
            }

            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            this.AddParameter(new RoverGroundWaypointPara(targetBody, "Rover Waypoint", RcLongitude, RcLatitude, 1.0, RoverName), null);
            this.AddParameter(new CollectScience(targetBody, BodyLocation.Surface), null);
            this.AddParameter(new ModuleGoal(WheelModule, "Wheels", false), null);
            this.AddParameter(new GetCrewCount(0), null);
            base.SetExpiry(3f, 10f);
            base.SetDeadlineYears(1f, targetBody);
            base.SetFunds(5000f * payMult, 35000f * payMult, 25000f * payMult, targetBody);
            base.SetReputation(5, 10, targetBody);
            base.SetScience(9, targetBody);
            this.agent = Tools.GetMalkuthAgent() ?? this.agent;
            return true;
        }
        public override bool CanBeCancelled()
        {
            return true;
        }
        public override bool CanBeDeclined()
        {
            return true;
        }

        protected override string GetNotes()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return string.Format(
                CultureInfo.InvariantCulture,
                "Target Waypoint on {0}: Lat {1:0.00}°, Lon {2:0.00}° (marked on map).",
                bodyName, RcLatitude, RcLongitude);
        }

        protected override string GetHashString()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return bodyName + " drive rover " + " - Total Done: " + TotalFinished + this.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Drive Rover " + RoverName + " to Waypoint and Conduct Science";
        }
        protected override string GetDescription()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            return "Drive your rover to the target survey waypoint on " + bodyName + " and gather science measurements.";
        }
        protected override string GetSynopsys()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            return "Drive rover " + RoverName + " on " + bodyName + " to the waypoint marker shown on the map screen and conduct science experiments nearby.";
        }
        protected override string MessageCompleted()
        {
            return "Great job reaching the survey waypoint with " + RoverName + "! Watch Mission Control for future rover assignments.";
        }
        protected override string MessageCancelled()
        {
            return "Rover survey contract cancelled.";
        }
        protected override string MessageFailed()
        {
            return "Rover survey contract failed.";
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "DunaTarget");
            Tools.ContractLoadCheck(node, ref RcLatitude, 0, RcLatitude, "RcLatitude");
            Tools.ContractLoadCheck(node, ref RcLongitude, 0, RcLongitude, "RcLongitude");
            Tools.ContractLoadCheck(node, ref WheelModule, "ModuleWheelBase", WheelModule, "WheelMod");
            Tools.ContractLoadCheck(node, ref RoverName, "Rover", RoverName, "RoverName");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("DunaTarget", bodyID);
            node.AddValue("RcLatitude", RcLatitude);
            node.AddValue("RcLongitude", RcLongitude);
            node.AddValue("WheelMod", WheelModule);
            node.AddValue("RoverName", RoverName);
        }

        public override bool MeetRequirements()
        {
            bool techUnlock = ResearchAndDevelopment.GetTechnologyState("fieldScience") == RDTech.State.Available;
            bool techUnlock2 = ResearchAndDevelopment.GetTechnologyState("electrics") == RDTech.State.Available;
            return techUnlock && techUnlock2 && FindEligibleLandedRovers().Count > 0;
        }
    }
}
