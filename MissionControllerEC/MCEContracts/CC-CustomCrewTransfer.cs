using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Contracts;
using Contracts.Parameters;
using KSP.UI.Screens;
using KSP;
using System.Text;
using KSPAchievements;
using MissionControllerEC.MCEParameters;
using KSP.Localization;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEContracts
{
    #region Custom Crew Transfer Contract
    public class CustomCrewTransfer : CustomContractBase
    {
        CelestialBody targetBody = null;
        public string vesselName, vesselId, ContractPlayerName;
        public bool Startcrewtrans;
        public int crewAmount, touristCount, totalContracts, TotalFinished, outgoingReturnCount;
        public SaveInfo.CrewTransferMode transferMode = SaveInfo.CrewTransferMode.RoundTrip;
        public double crewTime;
        public string CTitle = "Supply your Station Or Base with ";
        ContractParameter ctrans1, ctrans2, ctrans3;

        protected override string RequiredTechNode => "advFlightControl";

        protected override bool LegacyPendingFlag
        {
            get => SaveInfo.crewContractOn;
            set => SaveInfo.crewContractOn = value;
        }

        protected override string NotificationTitle => ContractPlayerName;

        protected override bool GenerateCustom()
        {
            totalContracts = GetCurrentInstanceCount();
            TotalFinished = GetCompletedInstanceCount();

            SaveInfo.EnsureCrewTransferDefaults();
            targetBody = Tools.GetSafeBody(SaveInfo.crewBodyIDX);
            if (targetBody == null)
            {
                return false;
            }
            vesselName = SaveInfo.crewVesName;
            vesselId = SaveInfo.crewVesid;
            if (string.IsNullOrEmpty(vesselId) || vesselId == "none" || vesselId == "None Loaded")
            {
                return false;
            }
            transferMode = SaveInfo.crewTransferMode;
            if (transferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
            {
                touristCount = 0;
                crewAmount = Math.Max(1, SaveInfo.crewAmount);
            }
            else if (transferMode == SaveInfo.CrewTransferMode.CrewRotation)
            {
                touristCount = SaveInfo.transferTouristTrue ? Math.Max(0, Math.Min(6, SaveInfo.transferTouristAmount)) : 0;
                crewAmount = Math.Max(1, SaveInfo.crewAmount);

                int stationCrew = CrewTransferVesselHelper.CountNonTouristCrewByVesselId(vesselId);
                if (FlightGlobals.Vessels != null && stationCrew <= 0)
                    return false;

                outgoingReturnCount = stationCrew > 0 ? Math.Min(crewAmount, stationCrew) : crewAmount;
            }
            else
            {
                touristCount = SaveInfo.transferTouristTrue ? Math.Max(0, Math.Min(6, SaveInfo.transferTouristAmount)) : 0;
                crewAmount = touristCount > 0 ? Math.Max(0, SaveInfo.crewAmount) : Math.Max(1, SaveInfo.crewAmount);
            }

            crewTime = Math.Max(0, SaveInfo.crewTime);
            double timemultiplier = Tools.ConvertDays(crewTime);

            ContractPlayerName = SaveInfo.crewTransferName;

            this.ctrans1 = this.AddParameter(new TargetDockingGoal(vesselId, vesselName), null);
            ctrans1.SetFunds(2000, 2000, targetBody);
            ctrans1.SetReputation(3, targetBody);

            if (transferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
            {
                this.ctrans3 = this.AddParameter(new CrewStationDeliveryParameter(vesselId, vesselName, crewAmount, false), null);
                ctrans3.SetFunds(1500, 1500, targetBody);
                ctrans3.SetReputation(3, targetBody);

                float mult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
                base.SetExpiry(15f, 40f);
                base.SetDeadlineYears(700, targetBody);
                base.SetReputation(12f, 24f, targetBody);
                base.SetFunds(6000 * mult, 38000 * mult, 38000 * mult, targetBody);
            }
            else if (transferMode == SaveInfo.CrewTransferMode.CrewRotation)
            {
                if (crewTime > 0)
                {
                    this.ctrans2 = this.AddParameter(
                        new TimeCountdownDocking(targetBody, crewTime, "Complete handover overlap aboard station ", vesselId, vesselName),
                        null);
                    ctrans2.SetFunds(Tools.RandomNumber(700, 1000) * (float)timemultiplier, targetBody);
                    ctrans2.SetReputation(3, targetBody);
                }

                ContractParameter deliveryParam = this.AddParameter(new CrewStationDeliveryParameter(vesselId, vesselName, crewAmount, true), null);
                deliveryParam.SetFunds(2000, 2000, targetBody);
                deliveryParam.SetReputation(3, targetBody);

                this.ctrans3 = this.AddParameter(new CrewRotationReturnParameter(vesselId, vesselName, outgoingReturnCount), null);
                ctrans3.SetFunds(2500, 2500, Planetarium.fetch.Home);
                ctrans3.SetReputation(4, Planetarium.fetch.Home);

                AddTouristParameters(timemultiplier);

                float mult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
                base.SetExpiry(15f, 40f);
                base.SetDeadlineYears(700, targetBody);
                base.SetReputation(18f, 36f, targetBody);
                base.SetFunds(10000 * mult, 62000 * mult, 62000 * mult, targetBody);
            }
            else
            {
                this.ctrans2 = this.AddParameter(new TimeCountdownDocking(targetBody, crewTime, "Crew will Stay For This Amount Of Time ", vesselId, vesselName), null);
                ctrans2.SetFunds(Tools.RandomNumber(600, 900) * (float)timemultiplier, targetBody);
                ctrans2.SetReputation(3, targetBody);
                this.AddParameter(new GetCrewCount(crewAmount), null);

                AddTouristParameters(timemultiplier);

                this.ctrans3 = this.AddParameter(new LandingParameters(Planetarium.fetch.Home, true), null);
                ctrans3.SetFunds(2000, 2000, Planetarium.fetch.Home);
                ctrans3.SetReputation(3, Planetarium.fetch.Home);
                base.SetExpiry(15f, 40f);
                base.SetDeadlineYears(700, targetBody);
                base.SetReputation(15f, 30f, targetBody);
                base.SetFunds(8000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 52000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 52000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
            }

            return true;
        }

        private void AddTouristParameters(double timemultiplier)
        {
            if (touristCount <= 0)
                return;

            SaveInfo.TourisNames2.Clear();
            Tools.CivilianName2();
            int test = 1;

            foreach (string name in SaveInfo.TourisNames2)
            {
                if (test <= touristCount)
                {
                    FinePrint.Contracts.Parameters.KerbalTourParameter Kerbaltour2 = new FinePrint.Contracts.Parameters.KerbalTourParameter(name, ProtoCrewMember.Gender.Female);
                    this.AddParameter(Kerbaltour2);
                    Kerbaltour2.SetFunds(Tools.RandomNumber(800, 1900) * (float)timemultiplier, targetBody);
                    Kerbaltour2.AddParameter(new TargetDockingGoal(vesselId, vesselName));
                    Kerbaltour2.AddParameter(new LandOnBody(Planetarium.fetch.Home));
                    test++;
                }
            }
        }

        protected override void OnCustomAccepted()
        {
            if (touristCount > 0)
            {
                if (SaveInfo.TourisNames2.Count == 0)
                    Tools.CivilianName2();
                Tools.SpawnCivilianKerbMCE2(touristCount);
            }

            if (transferMode == SaveInfo.CrewTransferMode.OneWayDelivery ||
                transferMode == SaveInfo.CrewTransferMode.CrewRotation)
            {
                Vessel station = CrewTransferVesselHelper.FindStationVessel(0, 0, vesselId, vesselName);
                uint anchorId = 0;
                uint rootId = 0;
                List<string> stationCrew = new List<string>();
                if (station != null)
                {
                    CrewTransferVesselHelper.CaptureStationAnchorAndRoot(station, out anchorId, out rootId);
                    stationCrew = CrewTransferVesselHelper.GetNonTouristCrewNames(station);
                }

                if (transferMode == SaveInfo.CrewTransferMode.CrewRotation)
                    outgoingReturnCount = Math.Min(crewAmount, stationCrew.Count);

                foreach (ContractParameter param in this.AllParameters)
                {
                    if (param is CrewStationDeliveryParameter deliveryParam)
                    {
                        deliveryParam.InitializeStationSnapshot(
                            anchorId,
                            rootId,
                            transferMode == SaveInfo.CrewTransferMode.CrewRotation ? stationCrew : null);
                    }
                    else if (param is CrewRotationReturnParameter returnParam)
                    {
                        returnParam.InitializeStationSnapshot(anchorId, rootId, stationCrew, outgoingReturnCount);
                    }
                }
            }
        }
        protected override void OnCancelled()
        {
            Tools.CivilianGoHome2();
        }

        protected override void OnFailed()
        {
            Tools.CivilianGoHome2();
        }

        protected override void OnOfferExpired()
        {
            Tools.CivilianGoHome2();
        }
        protected override void OnCompleted()
        {
            Tools.CivilianGoHome2();
        }
        protected override string GetHashString()
        {
            return transferMode.ToString() + " " + crewAmount + " Crew To (" + vesselName + ") for " + Tools.formatTime(crewTime) + " Over " + targetBody.bodyName + this.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Vessel" : vesselName;
            return Tools.AppendBodyIfMissing(ContractPlayerName + " (" + safeVessel + ")", targetBody);
        }
        protected override string GetDescription()
        {

            return Localizer.Format("#autoLOC_MCE2_Custom_Land_Orbit_Contract_ContractDescription_Set");
        }
        protected override string GetNotes()
        {
            if (transferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                return "Your crew ship must be launched after accepting this contract. Once docked with the delivered crew aboard (and any arrival timer finished), the mission completes with no return trip.";
            if (transferMode == SaveInfo.CrewTransferMode.CrewRotation)
                return "Your relief ship must be launched after accepting this contract. Leave the relief crew aboard the station and return the outgoing crew safely to Kerbin using either the new ship or a docked return craft.";
            return Localizer.Format("#autoLOC_MissionController2_1000276");		// #autoLOC_MissionController2_1000276 = Vessel must be a new vessel launched after accepting this contract!
        }
        protected override string GetSynopsys()
        {
            return SaveInfo.TransferCrewDesc;
        }

        protected override string GetCustomCompletedMessage()
        {
            Tools.CivilianGoHome2();
            if (transferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                return "You safely delivered " + crewAmount + " crew member(s) to " + vesselName + "! Your new station crew is ready for duty.";
            if (transferMode == SaveInfo.CrewTransferMode.CrewRotation)
                return "Station handover complete at " + vesselName + "! The relief crew is aboard and the outgoing crew returned safely to Kerbin.";
            return Localizer.Format("#autoLOC_MissionController2_1000278") + " " + vesselName + " " + Localizer.Format("#autoLOC_MissionController2_1000279") + " " + Tools.formatTime(crewTime) + " " + Localizer.Format("#autoLOC_MissionController2_1000280") +		// #autoLOC_MissionController2_1000278 = You have Delivered your Crew to 		// #autoLOC_MissionController2_1000279 = And spent 		// #autoLOC_MissionController2_1000280 =  at your Station/Base\n\n
                Localizer.Format("#autoLOC_MissionController2_1000281");		// #autoLOC_MissionController2_1000281 =  If you're done, you can turn off Crew Contracts in the MCE Information Window.  Please note it will take a few contract cycles for them to disappear! 
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref vesselName, "defaults Loaded Error", vesselName, "vesselname");
            Tools.ContractLoadCheck(node, ref vesselId, "defaults", vesselId, "vesselid");
            Tools.ContractLoadCheck(node, ref ContractPlayerName, "Woops Defaults Loaded Error", ContractPlayerName, "contractplayername");
            Tools.ContractLoadCheck(node, ref crewAmount, 1, crewAmount, "crew");
            Tools.ContractLoadCheck(node, ref touristCount, 0, touristCount, "touristcount");
            Tools.ContractLoadCheck(node, ref crewTime, 10000, crewTime, "time");
            Tools.ContractLoadCheck(node, ref CTitle, "Defaults Loaded Error", CTitle, "ctitle");

            int loadedMode = 0;
            Tools.ContractLoadCheck(node, ref loadedMode, 0, loadedMode, "transfermode");
            loadedMode = Math.Max(0, Math.Min(2, loadedMode));
            transferMode = (SaveInfo.CrewTransferMode)loadedMode;
            Tools.ContractLoadCheck(node, ref outgoingReturnCount, 0, outgoingReturnCount, "outgoingreturncount");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            Debug.LogWarning("(supply) target body saved as " + bodyID);
            node.AddValue("targetBody", bodyID);
            node.AddValue("vesselname", vesselName);
            node.AddValue("vesselid", vesselId);
            node.AddValue("contractplayername", ContractPlayerName);
            node.AddValue("crew", crewAmount);
            node.AddValue("touristcount", touristCount);
            node.AddValue("time", crewTime);
            node.AddValue("ctitle", CTitle);
            node.AddValue("transfermode", (int)transferMode);
            node.AddValue("outgoingreturncount", outgoingReturnCount);
        }
    }
    #endregion
}
