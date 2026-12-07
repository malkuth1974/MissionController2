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
using MissionControllerEC.PartModules;
using KSP.Localization;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEContracts
{
    #region Repair Goal Contract
    public class MCE_Repair_Goal : Contract
    {
        CelestialBody targetBody = null;
        public int planetIDX = 1;
        public string vesselID, vesselName;
        public uint repairPanelFlightId = 0;
        public bool NoVessel = false;
        public string titleName = "Repair Vessel ";
        public double maxApA;
        ContractParameter repairgoal2;
        public string Ctitle = "To Repair Vessel You must have at Least ";
        public int randomString = 0;
        public string repairSynopsysText = "None Loaded";
        public List<RepairVesselsList> repairvesselList = new List<RepairVesselsList>();

        public void findVeselWithRepairPart()
        {
            if (FlightGlobals.Vessels == null) return;
            foreach (Vessel vs in FlightGlobals.Vessels)
            {
                if (vs == null || vs.protoVessel == null || vs.protoVessel.protoPartSnapshots == null || vs.mainBody == null)
                    continue;
                foreach (ProtoPartSnapshot p in vs.protoVessel.protoPartSnapshots)
                {
                    if (p == null || p.modules == null) continue;
                    foreach (ProtoPartModuleSnapshot m in p.modules)
                    {
                        if (m != null && m.moduleName.Equals("RepairPanel"))
                        {
                            // Include both Probes and Relays so ComSat/relay networks with Repair Panels qualify.
                            if (vs.vesselType == VesselType.Probe || vs.vesselType == VesselType.Relay)
                            {
                                double apA = vs.orbit != null ? vs.orbit.ApA : 0.0;
                                repairvesselList.Add(new RepairVesselsList(vs.vesselName, vs.id.ToString(), apA, vs.mainBody.flightGlobalsIndex, p.flightID));
                                Log.Info("Added Vessel " + vs.name + " To repair list for selection.");
                            }
                            else
                            { /*Log.Info("No satellites found with a Repair panel, Skiping satellite repair Contracts");*/ }
                        }
                        else
                        { /*Log.Info("Could not find any repair panels on vessel type satellites.  Make sure your placing repair panels on your satellites.");*/ }
                    }
                }
            }

        }
        public void changeNameRepairVes()
        {
            string originalName;
            bool found = false;
            foreach (Vessel vs in FlightGlobals.Vessels)
            {
                if (vs.id.ToString() == vesselID)
                {
                    originalName = vs.vesselName;
                    vs.vesselName = vs.vesselName.Replace(originalName, originalName + "(Repair)");
                    Log.Info("vessel original name is " + originalName + "new name " + vs.vesselName);
                    found = true;
                }
            }
            if (!found)
                Log.Info("Vessel ID does not match for repair contract");
        }

        public void NameBackOriginal()
        {
            bool found = false;
            foreach (Vessel vs in FlightGlobals.Vessels)
            {
                if (vs.id.ToString() == vesselID)
                {
                    vs.vesselName = vs.vesselName.Replace("(Repair)", "");
                    found = true;
                }
            }
            if (!found)
                Log.Info("could not find vessel name to change back.  Have to manually change it back.  Possible when docked name can't be changed since vessel doesn't exist while docked");
        }

        public void chooseVesselRepairFromList()
        {
            if (repairvesselList.Count > 0)
            {
                RepairVesselsList random = repairvesselList[SaveInfo.rnd.Next(repairvesselList.Count)];
                vesselID = random.vesselId.ToString();
                vesselName = random.vesselName.Replace("(unloaded)", "");
                maxApA = random.MaxApA;
                planetIDX = random.bodyidx;
                repairPanelFlightId = random.repairPanelFlightId;
                Debug.LogWarning("(repair)bodyIDX is: " + "   " + random.bodyidx);
                Debug.LogWarning("Random Repair Vessel Selected " + random.vesselName + "  " + random.vesselId + "  " + random.MaxApA);
                NoVessel = true;
            }
            else 
            { 
                Log.Info(" Vessel Selection Null for repair Contract, skipped process"); NoVessel = false; 
            }
        }

        public int totalContracts;
        public int TotalFinished;

        public void repairTextSelection()
        {
            switch (randomString)
            {
                case 0:
                    repairSynopsysText = "A section of the satellite has started to leak a small amount of fuel. EVA to the satellite's Repair Panel and seal the fault.";
                    break;
                case 1:
                    repairSynopsysText = "A bus switch controlling the satellite's heating unit has malfunctioned. EVA to the Repair Panel and switch over to the backup circuit.";
                    break;
                case 2:
                    repairSynopsysText = "Ground controllers detected a software glitch in the satellite's onboard computer. EVA to the Repair Panel to upload the patch.";
                    break;
                case 3:
                    repairSynopsysText = "Debris damaged one of the solar array hinges, leaving it offline. EVA to the Repair Panel to isolate the damaged wing and rebalance power.";
                    break;
                case 4:
                    repairSynopsysText = "The port attitude control unit has malfunctioned. EVA to the Repair Panel to recalibrate and bypass the faulty unit.";
                    break;
                default:
                    repairSynopsysText = "Ground control noticed spurious pitch-thruster firings disrupting satellite reception. EVA to the Repair Panel to correct the control fault.";
                    break;
            }
        }

        protected override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight)
            {
                return false;
            }
            totalContracts = ContractSystem.Instance.GetCurrentContracts<MCE_Repair_Goal>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<MCE_Repair_Goal>().Count();
            //Log.Info(" Repair Contract Totalcontracts " + totalContracts + " - " + " Total Finsihed " + TotalFinished);           
            if (totalContracts >= 1 || !HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().RepairContracts)
            {
                //Log.Info("contract is generated right now terminating Repair Vessel");
                return false;
            }
            //if (SaveInfo.RepairContractGeneratedOn == false)
            //{
            //    Debug.LogWarning("(Repair) contract random is false, contract not generated");
            //    return false;
            //}
            randomString = Tools.RandomNumber(0, 7);
            findVeselWithRepairPart();
            chooseVesselRepairFromList();
            if (!NoVessel)
            {
                return false;
            }
            int randomChance = Tools.RandomNumber(1, 100);
            if (randomChance < HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEReapairPercent)
            { return false; }
            repairTextSelection();
            targetBody = Tools.GetSafeBody(planetIDX);
            if (targetBody == null)
            {
                targetBody = Planetarium.fetch.Home;
            }

            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            if (maxApA < 120000)
            {
                base.SetFunds(8000f * payMult, 45000f * payMult, 45000f * payMult, targetBody);
                base.SetReputation(10f, 15f, targetBody);
            }
            else if (maxApA < 1000000)
            {
                base.SetFunds(12000f * payMult, 58000f * payMult, 58000f * payMult, targetBody);
                base.SetReputation(14f, 18f, targetBody);
            }
            else
            {
                base.SetFunds(16000f * payMult, 72000f * payMult, 72000f * payMult, targetBody);
                base.SetReputation(18f, 22f, targetBody);
            }

            string bodyName = Tools.GetCleanBodyName(targetBody);
            string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Satellite" : vesselName;
            titleName = "Repair " + safeVessel + " around " + bodyName + " (Engineer + EVA Repair Kit)";
            this.repairgoal2 = this.AddParameter(new RepairPanelPartCheck(titleName, vesselID, vesselName, repairPanelFlightId), null);
            repairgoal2.SetFunds(4000f * payMult, targetBody);
            repairgoal2.SetReputation(5, targetBody);
            base.SetExpiry(1f, 3f);
            base.SetDeadlineYears(1f, targetBody);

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

        protected override void OnAccepted()
        {
            changeNameRepairVes();
        }

        protected override void OnCancelled()
        {
            NameBackOriginal();
        }
        protected override void OnCompleted()
        {
            NameBackOriginal();
        }

        protected override string GetHashString()
        {
            return "Repair Vessel " + vesselName + " by docking with it, then repairing it" + this.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Satellite" : vesselName;
            string bodyName = Tools.GetCleanBodyName(targetBody ?? Tools.GetSafeBody(planetIDX));
            return "Repair Satellite: " + safeVessel + " (" + bodyName + ")";
        }
        protected override string GetDescription()
        {
            //those 3 strings appear to do nothing
            return Localizer.Format("#autoLOC_MissionController2_1000188");		// #autoLOC_MissionController2_1000188 = An issue has arisen with one of our satellites in orbit, we would like to contract your agency to launch and fix this issue.\n\n How To conduct repairs:\n\n 1. You need An Engineer Kerbal to conduct the repairs.\n 2. Launch and intercept the target satellite (no need to dock unless you want to). \n 3. Conduct an EVA with an enginerr kerbal.\n 4. Go to the nearest Repair Panel and Open the Repair Panel and select Test System.\n6. Once system is tested and passes, select Repair.  All done!
        }
        protected override string GetNotes()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000189");		// #autoLOC_MissionController2_1000189 = How To conduct repairs:\n\n 1. You need an Engineer kerbal.\n 2. Launch and intercept the target satellite (no need to dock unless you want to). \n 3. Conduct an EVA with a Kerbal.\n 4. Go to the nearest Repair Panel and Open the Repair Panel and select Test System.\n6. Once system is tested and passes, select Repair.  All done!
        }
        protected override string GetSynopsys()
        {
            return repairSynopsysText;
        }
        protected override string MessageCompleted()
        {
            NoVessel = false;
            RepairPanel.repair = false;
            RepairPanel.repairedFlightId = 0;
            return Localizer.Format("#autoLOC_MissionController2_1000190") + " " + vesselName + " " + Localizer.Format("#autoLOC_MissionController2_1000191");		// #autoLOC_MissionController2_1000190 = You have successfully repaired our satellite 		// #autoLOC_MissionController2_1000191 = .  Thank you very much!
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref planetIDX, 1, planetIDX, "planetIDX");
            Tools.ContractLoadCheck(node, ref vesselID, "Default", vesselID, "VesselID");
            Tools.ContractLoadCheck(node, ref vesselName, "Vessel Name Not Loaded", vesselName, "VesselName");
            Tools.ContractLoadCheck(node, ref titleName, "Title Name Not Loaded", titleName, "titlename");
            Tools.ContractLoadCheck(node, ref maxApA, 300000, maxApA, "maxapa");
            Tools.ContractLoadCheck(node, ref Ctitle, "Title Not Loaded", Ctitle, "ctitle");
            Tools.ContractLoadCheck(node, ref randomString, 1, randomString, "randomstring");
            Tools.ContractLoadCheck(node, ref NoVessel, false, NoVessel, "novessel");
            Tools.ContractLoadCheck(node, ref repairSynopsysText, "Synopsys Not Loaded", repairSynopsysText, "repairsynop");
            if (!uint.TryParse(node.GetValue("repairpanelflightid"), out repairPanelFlightId))
                repairPanelFlightId = 0;
            targetBody = Tools.GetSafeBody(planetIDX) ?? (Planetarium.fetch != null ? Planetarium.fetch.Home : null);
        }
        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("planetIDX", planetIDX);
            node.AddValue("VesselID", vesselID);
            node.AddValue("VesselName", vesselName);
            node.AddValue("titlename", titleName);
            node.AddValue("maxapa", maxApA);
            node.AddValue("ctitle", Ctitle);
            node.AddValue("novessel", NoVessel);
            node.AddValue("randomstring", randomString);
            node.AddValue("repairsynop", repairSynopsysText);
            node.AddValue("repairpanelflightid", repairPanelFlightId);
        }

        //for testing purposes
        public override bool MeetRequirements()
        {
            bool techUnlock = Tools.IsTechUnlocked("advConstruction");
            if (techUnlock)
            {
                //Debug.LogWarning("Attempting To generate Repair Contract");
                return true;
            }
            else
                return false;
        }
    }
    #endregion  
    #region Repair Station Contract
    public class MCE_Repair_Station : Contract
    {
        CelestialBody targetBody = null;
        public int planetIDX = 1;
        public string vesselID;
        public string vesselName;
        public uint repairPanelFlightId = 0;
        public bool NoVessel = false;
        public string titleName = "Test";
        public string stationRepSynopse = "None";
        ContractParameter repairgoal2;
        public string Ctitle = "To Repair Station You must have at Least ";
        public List<RepairVesselsList> repairvesselListStations = new List<RepairVesselsList>();

        public int randomString = 0;

        public void findVeselWithRepairPartAndStation()
        {
            if (FlightGlobals.Vessels == null) return;
            foreach (Vessel vs in FlightGlobals.Vessels)
            {
                if (vs == null || vs.protoVessel == null || vs.protoVessel.protoPartSnapshots == null || vs.mainBody == null)
                    continue;
                foreach (ProtoPartSnapshot p in vs.protoVessel.protoPartSnapshots)
                {
                    if (p == null || p.modules == null) continue;
                    foreach (ProtoPartModuleSnapshot m in p.modules)
                    {
                        if (m != null && m.moduleName.Equals("RepairPanel"))
                        {
                            if (vs.vesselType == VesselType.Station)
                            {
                                double apA = vs.orbit != null ? vs.orbit.ApA : 0.0;
                                repairvesselListStations.Add(new RepairVesselsList(vs.vesselName, vs.id.ToString(), apA, vs.mainBody.flightGlobalsIndex, p.flightID));

                            }
                            else
                            {
                                //Log.Info("Could not find station with a repair panel, if you want these types of contracts place a repair panel anywhere on your station.");
                            }
                        }
                        else
                        {
                            //Log.Info("Could not find station with a repair panel, if you want these types of contracts place a repair panel anywhere on your station.");
                        }
                    }
                }
            }

        }

        public void chooseVesselRepairStationFromList()
        {
            if (repairvesselListStations.Count > 0)
            {
                RepairVesselsList random = repairvesselListStations[SaveInfo.rnd.Next(repairvesselListStations.Count)];
                vesselID = random.vesselId.ToString();
                vesselName = random.vesselName.Replace("(unloaded)", "");
                planetIDX = random.bodyidx;
                repairPanelFlightId = random.repairPanelFlightId;
                //Debug.LogWarning("(repair station)bodyIDX is: " + random.bodyidx);
                //Debug.LogWarning("Random Repair Orbital Station Selected " + random.vesselName + "  " + random.vesselId + "  " + random.MaxApA);
                NoVessel = true;
            }
            else { /*Log.Error(" Vessel Selection Null, skiped process"); NoVessel = false;*/ }
        }

        public int totalContracts;
        public int TotalFinished;

        public void repairStationSelect()
        {
            switch (randomString)
            {
                case 0:
                    stationRepSynopse = "A solar panel section overloaded last night. We isolated the damaged array, and we need you to reprogram the power bus to compensate.";
                    break;
                case 1:
                    stationRepSynopse = "Main Bus Switching Unit MBSU-1 aboard " + vesselName + " ceased responding. EVA to the Repair Panel to reset the power routing system.";
                    break;
                case 2:
                    stationRepSynopse = "An incorrect command sequence caused the altitude maintenance thrusters to misfire during a re-boost. Repair the controller via the Repair Panel.";
                    break;
                case 3:
                    stationRepSynopse = "Cooling Loop A (starboard side) has failed, halving station cooling capacity. Use the Repair Panel to rebalance thermal loops and restore redundancy.";
                    break;
                case 4:
                    stationRepSynopse = "A replacement sequential shunt unit (SSU) for Power Bus 3A needs to be initialized. EVA to the Repair Panel and bring the unit online.";
                    break;
                case 5:
                    stationRepSynopse = "A Space-to-Ground Transmitter controller and camera pan-tilt assembly failed near the Repair Panel. Conduct an EVA and repair both systems.";
                    break;
                default:
                    stationRepSynopse = "A fuel leak has been isolated from Mission Control, but the feed lines must be recalibrated on-site via the Repair Panel.";
                    break;
            }
        }

        protected override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight)
            {
                return false;
            }
            totalContracts = ContractSystem.Instance.GetCurrentContracts<MCE_Repair_Station>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<MCE_Repair_Station>().Count();
            if (totalContracts >= 1 || !HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().RepairContracts)
            {
                //Debug.LogWarning("Total Repair station Contracts is greater then one Repair Contract Not Generated");
                return false;
            }
            //if (SaveInfo.RepairStationContractGeneratedOn == false)
            //{
            //    Debug.LogWarning("(Repair Station) contract random is false, contract not generated");
            //    return false;
            //}
            findVeselWithRepairPartAndStation();
            chooseVesselRepairStationFromList();
            randomString = Tools.RandomNumber(0, 7);
            targetBody = Tools.GetSafeBody(planetIDX);
            if (targetBody == null)
            {
                targetBody = Planetarium.fetch.Home;
            }
            if (!NoVessel)
            {
                return false;
            }
            string bodyName = Tools.GetCleanBodyName(targetBody);
            string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Station" : vesselName;
            titleName = "Repair " + safeVessel + " around " + bodyName + " (Engineer + EVA Repair Kit)";
            int randomChance = Tools.RandomNumber(1, 100);
            if (randomChance < HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEReapairPercent)
            { return false; }
            repairStationSelect();

            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            this.AddParameter(new EvaGoal(targetBody), null);
            this.repairgoal2 = this.AddParameter(new RepairPanelPartCheck(titleName, vesselID, vesselName, repairPanelFlightId), null);
            repairgoal2.SetFunds(3000f * payMult, targetBody);
            repairgoal2.SetReputation(5, targetBody);
            //this.AddParameter(new ResourceSupplyGoal(repairParts, RPamount, Ctitle), null);
            base.SetExpiry(1f, 3f);
            base.SetDeadlineYears(1f, targetBody);
            base.SetFunds(5000f * payMult, 38000f * payMult, 35000f * payMult, targetBody);
            base.SetReputation(18f, 25f, targetBody);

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

        protected override string GetHashString()
        {
            return "EVA and repair Space Station " + this.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Station" : vesselName;
            string bodyName = Tools.GetCleanBodyName(targetBody ?? Tools.GetSafeBody(planetIDX));
            return "Repair Space Station: " + safeVessel + " (" + bodyName + ")";
        }
        protected override string GetDescription()
        {
            return "Space Station " + vesselName + " is experiencing system issues and needs an on-site EVA repair.\n\n" +
                "How to conduct repairs:\n" +
                "1. Send an Engineer Kerbal carrying at least 1 EVA Repair Kit in their inventory.\n" +
                "2. Conduct an EVA and move close to the Repair Panel.\n" +
                "3. Select Open Door, then click 1. Test Systems (Engineer Check).\n" +
                "4. Slide the requested system to 100%, then click 2. Complete Repair (consumes 1 EVA Repair Kit).";
        }
        protected override string GetNotes()
        {
            return "How to conduct repairs:\n" +
                "1. Bring an Engineer Kerbal with at least 1 EVA Repair Kit in their EVA inventory.\n" +
                "2. EVA to the Repair Panel and select Open Door.\n" +
                "3. Click 1. Test Systems (Engineer Check), slide the requested system to 100%, then click 2. Complete Repair.";
        }
        protected override string GetSynopsys()
        {
            return stationRepSynopse;
        }
        protected override string MessageCompleted()
        {
            NoVessel = false;
            RepairPanel.repair = false;
            RepairPanel.repairedFlightId = 0;
            return "You have successfully repaired the Space Station " + vesselName + ".  Hopefully that will be the last of these issues!";
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref planetIDX, 1, planetIDX, "planetIDX");
            Tools.ContractLoadCheck(node, ref vesselID, "Default", vesselID, "VesselID");
            Tools.ContractLoadCheck(node, ref vesselName, "Woops Default Loaded", vesselName, "VesselName");
            Tools.ContractLoadCheck(node, ref titleName, "Woops Default Loaded", titleName, "titlename");
            Tools.ContractLoadCheck(node, ref Ctitle, "Woops Default Loaded", Ctitle, "ctitle");
            Tools.ContractLoadCheck(node, ref randomString, 1, randomString, "randomstring");
            Tools.ContractLoadCheck(node, ref NoVessel, false, NoVessel, "novessel");
            Tools.ContractLoadCheck(node, ref stationRepSynopse, "Synopse Not loaded", stationRepSynopse, "stationsynop");
            if (!uint.TryParse(node.GetValue("repairpanelflightid"), out repairPanelFlightId))
                repairPanelFlightId = 0;
            targetBody = Tools.GetSafeBody(planetIDX) ?? (Planetarium.fetch != null ? Planetarium.fetch.Home : null);
        }
        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("planetIDX", planetIDX);
            node.AddValue("VesselID", vesselID);
            node.AddValue("VesselName", vesselName);
            node.AddValue("titlename", titleName);
            node.AddValue("ctitle", Ctitle);
            node.AddValue("randomstring", randomString);
            node.AddValue("novessel", NoVessel);
            node.AddValue("stationsynop", stationRepSynopse);
            node.AddValue("repairpanelflightid", repairPanelFlightId);
        }

        public override bool MeetRequirements()
        {
            bool techUnlock = Tools.IsTechUnlocked("advConstruction");
            if (techUnlock)
                return true;
            else
                return false;
        }
    }
    #endregion


}
