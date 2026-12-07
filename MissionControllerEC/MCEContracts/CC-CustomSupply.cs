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
    #region Custom Supply Contract
    public class CustomSupply : CustomContractBase
    {
        CelestialBody targetBody = null;
        public string vesselName, vesselId, ResourceName, ContractPlayerName;
        public bool StartSupply;
        public double resourcesAmount;
        public int totalContracts, TotalFinished;
        public string CTitle = Localizer.Format("#autoLOC_MCE_Supply_your_Station_Or_Base_with");
        ContractParameter suppy1, suppy2;

        protected override string RequiredTechNode => "advFlightControl";

        protected override bool LegacyPendingFlag
        {
            get => SaveInfo.supplyContractOn;
            set => SaveInfo.supplyContractOn = value;
        }

        protected override string NotificationTitle => ContractPlayerName;

        protected override bool GenerateCustom()
        {
            totalContracts = GetCurrentInstanceCount();
            TotalFinished = GetCompletedInstanceCount();

            SaveInfo.EnsureResourceSupplyDefaults();
            targetBody = Tools.GetSafeBody(SaveInfo.SupplyBodyIDX);
            if (targetBody == null)
            {
                return false;
            }
            vesselName = SaveInfo.SupplyVesName;
            vesselId = SaveInfo.SupplyVesId;
            if (string.IsNullOrEmpty(vesselId) || vesselId == "none" || vesselId == "None Loaded")
            {
                return false;
            }
            ResourceName = SaveInfo.ResourceName;
            if (string.IsNullOrEmpty(ResourceName) || ResourceName == "None Loaded")
            {
                return false;
            }
            resourcesAmount = Math.Max(1.0, SaveInfo.supplyAmount);

            ContractPlayerName = SaveInfo.SupplyContractName;

            this.suppy1 = this.AddParameter(new TargetDockingGoal(vesselId, vesselName), null);
            suppy1.SetFunds(1000, 2000, targetBody);
            suppy1.SetReputation(5, 10, targetBody);
            this.suppy2 = this.AddParameter(new ResourceSupplyGoal(ResourceName, resourcesAmount, CTitle, true), null);
            suppy2.SetFunds(1000, 2000, targetBody);
            suppy2.SetReputation(5, 10, targetBody);
            base.SetExpiry(1f, 10f);
            base.SetDeadlineYears(.3f, targetBody);
            base.SetReputation(12f, 25f, targetBody);
            base.SetFunds(6000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 38000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 38000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);

            return true;
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000272") + " " + vesselName + " " + Localizer.Format("#autoLOC_MissionController2_1000273") + " " + targetBody.bodyName + " " + Localizer.Format("#autoLOC_MissionController2_1000274") + TotalFinished + this.MissionSeed.ToString();		// #autoLOC_MissionController2_1000272 = Supply your base or station (		// #autoLOC_MissionController2_1000273 = ) with supplies. Location is 		// #autoLOC_MissionController2_1000274 =  - Total Done: 
        }
        protected override string GetTitle()
        {
            string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Vessel" : vesselName;
            return Tools.AppendBodyIfMissing(ContractPlayerName + " (" + safeVessel + ")", targetBody);
        }
        protected override string GetDescription()
        {

            return Localizer.Format("#autoLOC_MCE2_Custom_Land_Orbit_Contract_ContractDescription_Set") + " " + targetBody.bodyName;
        }
        protected override string GetNotes()
        {
            return Localizer.Format("#autoLOC_MCE_Custom_Supply_Contract_GetNotes");
        }
        protected override string GetSynopsys()
        {
            return SaveInfo.ResourceTransferConDesc;
        }

        protected override string GetCustomCompletedMessage()
        {
            return Localizer.Format("#autoLOC_MCE_Custom_Supply_Contract_FinishedContract");
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref vesselName, "defaults Loaded Error", vesselName, "vesselname");
            Tools.ContractLoadCheck(node, ref vesselId, "defaults", vesselId, "vesselid");
            Tools.ContractLoadCheck(node, ref ContractPlayerName, "Woops Defaults Loaded Error", ContractPlayerName, "contractplayername");
            Tools.ContractLoadCheck(node, ref ResourceName, "Woops Defaults Loaded Error", ResourceName, "supplies");
            Tools.ContractLoadCheck(node, ref resourcesAmount, 1, resourcesAmount, "resourceamount");
            Tools.ContractLoadCheck(node, ref CTitle, "Defaults Loaded Error", CTitle, "ctitle");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            Debug.LogWarning("(supply) target body saved as " + bodyID);
            node.AddValue("targetBody", bodyID);
            node.AddValue("vesselname", vesselName);
            node.AddValue("vesselid", vesselId);
            node.AddValue("contractplayername", ContractPlayerName);
            node.AddValue("supplies", ResourceName);
            node.AddValue("resourceamount", resourcesAmount);
            node.AddValue("ctitle", CTitle);
        }
    }
    #endregion
}
