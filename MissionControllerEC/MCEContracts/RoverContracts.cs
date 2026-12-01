using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Contracts;
using Contracts.Parameters;
using KSP;
using System.Text;
using KSPAchievements;
using MissionControllerEC.MCEParameters;
using KSP.Localization;

namespace MissionControllerEC.MCEContracts
{
    public class MCE_Rover_Contracts : Contract
    {
        private double RcLatitude = 0, RcLongitude = 0;
        public int totalContracts, TotalFinished;
        private string WheelModule = "ModuleWheelBase";
        CelestialBody targetBody;

        public void roverBodyNum(int bodyNum)
        {
            switch(bodyNum)
            {
                case 1:
                    targetBody = FlightGlobals.Bodies[2];
                    break;
                case 2:
                    targetBody = FlightGlobals.Bodies[6];
                    break;
                case 3:
                    targetBody = FlightGlobals.Bodies[7];
                    break;
                default:
                    targetBody = FlightGlobals.Bodies[6];
                    break;
            }
        }

        protected override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight) { return false; }
            totalContracts = ContractSystem.Instance.GetCurrentContracts<MCE_Rover_Contracts>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<MCE_Rover_Contracts>().Count();

            if (totalContracts >= 1)
            {
                return false;
            }
            if (!HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().MCERoverContracts)
            {
                return false;
            }
            roverBodyNum(Tools.RandomNumber(1, 3));
            
            if (targetBody == null)
            {
                return false;
            }
            RcLatitude = Tools.GetRandomLongOrLat(0, 180);
            RcLongitude = Tools.GetRandomLongOrLat(0, 180);
            if (RcLatitude == 0 || RcLongitude == 0)
            {
                return false;
            }
            this.AddParameter(new RoverLandingPositionCheck(targetBody, Localizer.Format("#autoLOC_MissionController2_1000177"), RcLongitude, RcLatitude, 125, false), null);		// #autoLOC_MissionController2_1000177 = Land a rover on 
            this.AddParameter(new ModuleGoal(WheelModule, "Wheels"), null);
            this.AddParameter(new GetCrewCount(0), null);
            base.SetExpiry(3f, 10f);
            base.SetDeadlineYears(3f, targetBody);
            base.SetFunds(25000, 125000, 125000, targetBody);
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
            return Localizer.Format("#autoLOC_MissionController2_1000178") + " " + RcLongitude + " Latitude " + RcLatitude + " " + Localizer.Format("#autoLOC_MissionController2_1000179") + targetBody.name;		// #autoLOC_MissionController2_1000178 = Your Landing Zone is Longitude 		// #autoLOC_MissionController2_1000179 =  You will see a landing marker on the Map for 
        }

        protected override string GetHashString()
        {
            return targetBody.bodyName + " " + Localizer.Format("#autoLOC_MissionController2_1000180") + " - Total Done: " + TotalFinished + this.MissionSeed.ToString();		// #autoLOC_MissionController2_1000180 =  Land rover 
        }
        protected override string GetTitle()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000181") + " " + targetBody.bodyName + " " + Localizer.Format("#autoLOC_MissionController2_1000182");		// #autoLOC_MissionController2_1000181 = Launch Rover To 		// #autoLOC_MissionController2_1000182 =  And Land
        }
        protected override string GetDescription()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000183");		// #autoLOC_MissionController2_1000183 = Land on duna with a rover
        }
        protected override string GetSynopsys()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000184") + " " + targetBody.name + " " + Localizer.Format("#autoLOC_MissionController2_1000185") + targetBody.name + " " + Localizer.Format("#autoLOC_MissionController2_1000186") +		// #autoLOC_MissionController2_1000184 = You must land on 		// #autoLOC_MissionController2_1000185 =  with a rover. If you check 		// #autoLOC_MissionController2_1000186 =  on the map screen you will see the landing site represented by a waypoint marker.  You must get as close 
                Localizer.Format("#autoLOC_MissionController2_1000187");		// #autoLOC_MissionController2_1000187 =  to this landing site as possible for the mission to be a success.  After you land we will periodically send you new contracts for this rover.  These contracts will require you to travel with the rover to the new waypoint, or possibly multiple waypoints to conduct science.  Good luck.
        }
        protected override string MessageCompleted()
        {
            SaveInfo.RoverLanded = true;
            SaveInfo.RoverName = FlightGlobals.ActiveVessel != null
                ? FlightGlobals.ActiveVessel.vesselName.Replace("(unloaded)", "")
                : "Rover";
            SaveInfo.SavedRoverLat = RcLatitude;
            SaveInfo.savedRoverLong = RcLongitude;
            SaveInfo.RoverBody = targetBody.flightGlobalsIndex;
            return "Nice landing on " + targetBody.bodyName + "! Our science team is reviewing surface data and will send rover survey waypoint contracts in Mission Control soon.";
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "DunaTarget");
            Tools.ContractLoadCheck(node, ref RcLatitude, 0, RcLatitude, "RcLatitude");
            Tools.ContractLoadCheck(node, ref RcLongitude, 0, RcLongitude, "RcLongitude");
            Tools.ContractLoadCheck(node, ref WheelModule, "ModuleWheel", WheelModule, "WheelMod");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("DunaTarget", bodyID);
            node.AddValue("RcLatitude", RcLatitude);
            node.AddValue("RcLongitude", RcLongitude);
            node.AddValue("WheelMod", WheelModule);
        }

        public override bool MeetRequirements()
        {
            bool techUnlock = ResearchAndDevelopment.GetTechnologyState("fieldScience") == RDTech.State.Available;
            bool techUnlock2 = ResearchAndDevelopment.GetTechnologyState("electrics") == RDTech.State.Available;
            if (techUnlock && techUnlock2 && SaveInfo.RoverLanded == false)
                return true;
            else
                return false;
        }
    }
    public class RoverContractsDrive : Contract
    {
        private double RcLatitude = 0;
        private double RcLongitude = 0;
        public int totalContracts;
        public int TotalFinished;
        private string WheelModule = "ModuleWheelBase";
        private string RoverName = "None";
        CelestialBody targetBody;

        protected override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight) { return false; }
            totalContracts = ContractSystem.Instance.GetCurrentContracts<RoverContractsDrive>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<RoverContractsDrive>().Count();

            if (totalContracts >= 1)
            {
                return false;
            }
            targetBody = Tools.GetSafeBody(SaveInfo.RoverBody);
            if (targetBody == null)
            {
                return false;
            }
            RcLatitude = Tools.GetRandomLongOrLat(SaveInfo.SavedRoverLat, 5);
            RcLongitude = Tools.GetRandomLongOrLat(SaveInfo.savedRoverLong, 8);
            RoverName = SaveInfo.RoverName;
            if (RcLatitude == 0 || RcLongitude == 0)
            {
                return false;
            }
            this.AddParameter(new RoverGroundWaypointPara(targetBody, "Drive Rover", RcLongitude, RcLatitude, 2, RoverName), null);
            this.AddParameter(new CollectScience(targetBody, BodyLocation.Surface), null);
            this.AddParameter(new ModuleGoal(WheelModule, "Wheels"), null);
            this.AddParameter(new GetCrewCount(0), null);
            base.SetExpiry(3f, 10f);
            base.SetDeadlineYears(1f, targetBody);
            base.SetFunds(500, 5000, 3000, targetBody);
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
            return "Your waypoint is located at Longitude: " + RcLongitude + " Latitude: " + RcLatitude + " You will see a waypoint marker on the Map for " + targetBody.name;
        }

        protected override string GetHashString()
        {
            return targetBody.bodyName + " drive rover " + " - Total Done: " + TotalFinished + this.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Drive Rover " + RoverName + " to Waypoint and Conduct Science";
        }
        protected override string GetDescription()
        {
            return "Drive your rover to the target survey waypoint on " + targetBody.name + " and gather science measurements.";
        }
        protected override string GetSynopsys()
        {
            return "Drive rover " + RoverName + " on " + targetBody.name + " to the waypoint marker shown on the map screen and conduct science experiments nearby.";
        }
        protected override string MessageCompleted()
        {
            SaveInfo.RoverLanded = false;
            return "Great job reaching the survey waypoint! Watch Mission Control for future rover assignments.";
        }
        protected override string MessageCancelled()
        {
            SaveInfo.RoverLanded = false;
            return "Rover contract cancelled; resetting rover mission state.";
        }
        protected override string MessageFailed()
        {
            SaveInfo.RoverLanded = false;
            return "Rover survey contract failed; resetting rover mission state.";
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "DunaTarget");
            Tools.ContractLoadCheck(node, ref RcLatitude, 0, RcLatitude, "RcLatitude");
            Tools.ContractLoadCheck(node, ref RcLongitude, 0, RcLongitude, "RcLongitude");
            Tools.ContractLoadCheck(node, ref WheelModule, "ModuleWheel", WheelModule, "WheelMod");
            Tools.ContractLoadCheck(node, ref RoverName, "Nothing Loaded", RoverName, "RoverName");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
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
            if (techUnlock && techUnlock2 && SaveInfo.RoverLanded == true)
                return true;
            else
                return false;
        }
    }
}