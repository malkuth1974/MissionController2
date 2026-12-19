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
    #region Custom Build Space Station
    public class CustomBuildStation : CustomContractBase
    {
        CelestialBody targetBody = null;
        public string ContractPlayerName;
        public int EmptycrewAmount, totalContracts, TotalFinished;
        public string CTitle = Localizer.Format("Build Space Station");
        public bool StartSpaceBuild = false;
        private bool overCapacityAwarded = false;
        private int awardedExtraSeats = 0;
        private double awardedBonusFunds = 0;
        private float awardedBonusRep = 0f;
        private bool expandMode = false;
        private string expandTargetName = string.Empty;
        private string expandSummary = string.Empty;
        ContractParameter Orbit1, crew1;

        protected override bool LegacyPendingFlag
        {
            get => SaveInfo.BuildSpaceStationOn;
            set => SaveInfo.BuildSpaceStationOn = value;
        }

        // MC3-REVIEW: Gate Space Station custom contracts behind Space Exploration (first hab/crew module).
        protected override string RequiredTechNode => "spaceExploration";

        protected override string NotificationTitle => ContractPlayerName;

        protected override bool GenerateCustom()
        {
            totalContracts = GetCurrentInstanceCount();
            TotalFinished = GetCompletedInstanceCount();

            targetBody = Tools.GetSafeBody(SaveInfo.BuildSpaceStationIDX);
            if (targetBody == null)
            {
                Log.Error("Could not find TargetBody for Build Station contract!!");
                return false;
            }

            SaveInfo.EnsureBuildSpaceStationDefaults();
            ContractPlayerName = SaveInfo.BuildSpaceStationName;
            expandMode = SaveInfo.BuildStationExpandMode;

            if (expandMode)
            {
                if (!SaveInfo.HasAnyStationExpansionDelta() || string.IsNullOrEmpty(SaveInfo.BuildStationTargetVesselId))
                {
                    Log.Warning("[MCE Station] Expand mode selected without valid target station or expansion deltas.");
                    return false;
                }

                Vessel station = CrewTransferVesselHelper.FindStationVessel(
                    0, 0, SaveInfo.BuildStationTargetVesselId, SaveInfo.BuildStationTargetVesselName);
                if (station == null)
                {
                    Log.Warning("[MCE Station] Could not locate target station for expansion: " + SaveInfo.BuildStationTargetVesselName);
                    return false;
                }

                targetBody = station.mainBody ?? Tools.GetSafeBody(SaveInfo.BuildSpaceStationIDX);
                if (targetBody == null)
                    return false;

                expandTargetName = CrewTransferVesselHelper.CleanVesselName(station.vesselName);
                StationExpansionMath.ExpansionRequirements req = new StationExpansionMath.ExpansionRequirements
                {
                    CrewSeats = SaveInfo.BuildStationExpandCrewSeats,
                    SolarGenerators = SaveInfo.BuildStationExpandSolarCount,
                    EcCapacity = SaveInfo.BuildStationExpandEcCapacity,
                    DockingPorts = SaveInfo.BuildStationExpandDockingPorts,
                    FuelCapacity = SaveInfo.BuildStationExpandFuelCapacity,
                    SpecialtyType = (int)SaveInfo.BuildStationExpandSpecialty
                };
                expandSummary = StationExpansionMath.BuildRequirementSummary(req);

                ContractParameter dockParam = AddParameter(new TargetDockingGoal(station.id.ToString(), expandTargetName), null);
                dockParam.DisableOnStateChange = true;
                dockParam.SetFunds(4500f * GetPayoutMultiplier(), targetBody);
                dockParam.SetReputation(2f, targetBody);

                ContractParameter expandParam = AddParameter(
                    new StationExpansionParameter(station, station.id.ToString(), expandTargetName, req), null);
                expandParam.SetFunds(6500f * GetPayoutMultiplier(), targetBody);
                expandParam.SetReputation(4f, targetBody);

                StationExpansionMath.ComputeExpansionEconomy(
                    req,
                    GetPayoutMultiplier(),
                    out double adv,
                    out double comp,
                    out double fail,
                    out float minRep,
                    out float maxRep);

                base.SetExpiry(15f, 40f);
                base.SetDeadlineYears(700, targetBody);
                base.SetReputation(minRep, maxRep, targetBody);
                base.SetFunds((float)adv, (float)comp, (float)fail, targetBody);
                return true;
            }

            EmptycrewAmount = Math.Max(1, SaveInfo.BuildSpaceStationCrewAmount);
            
            // MC3-REVIEW: Use InOrbitGoal + StationCrewCapacityGoal so older stations or pad vessels never auto-complete the contract.
            // Bug Fix & Lesson: Old station contracts checked crew capacity on any vessel, allowing launchpad craft or pre-existing stations
            // to auto-complete immediately. Requiring InOrbitGoal + a post-accept launch check in StationCrewCapacityGoal fixed both.
            this.Orbit1 = this.AddParameter(new InOrbitGoal(targetBody));
            Orbit1.SetFunds(2000 * EmptycrewAmount, 2000, targetBody);
            Orbit1.SetReputation(3 * EmptycrewAmount, targetBody);

            crew1 = this.AddParameter(new StationCrewCapacityGoal(targetBody, EmptycrewAmount), null);
            crew1.SetFunds(5000 * EmptycrewAmount, targetBody);
            crew1.SetReputation(2* EmptycrewAmount, targetBody);
            Tools.TryAddOptionalRepairPanel(this, targetBody);

            base.SetExpiry(15f, 40f);
            base.SetDeadlineYears(700, targetBody);
            base.SetReputation(15f, 30f, targetBody);
            base.SetFunds(15000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 75000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 75000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);

            return true;
        }

        protected override void OnCustomAccepted()
        {
            base.OnCustomAccepted();
            if (!expandMode)
                return;

            StationExpansionParameter expParam = null;
            for (int i = 0; i < ParameterCount; i++)
            {
                if (GetParameter(i) is StationExpansionParameter found)
                {
                    expParam = found;
                    expParam.RefreshBaselineOnAccepted();
                }
            }

            // Bug fix — Lesson learned: Keep sibling TargetDockingGoal synced with the target station
            // resolved at acceptance so docking GUID/name changes since offer generation cannot soft-lock docking.
            if (expParam != null)
            {
                for (int i = 0; i < ParameterCount; i++)
                {
                    if (GetParameter(i) is TargetDockingGoal dockGoal)
                        dockGoal.UpdateTargetVessel(expParam.TargetStationId, expParam.TargetStationName);
                }
            }
        }

        protected override string GetHashString()
        {
            if (expandMode)
                return "Expand Space Station " + expandTargetName + " " + (targetBody != null ? targetBody.bodyName : "") + " " + this.MissionSeed;
            return "Build Space Station In Orbit Of " + targetBody.bodyName + " " + this.MissionSeed;
        }
        protected override string GetTitle()
        {
            return Tools.AppendBodyIfMissing(ContractPlayerName, targetBody);
        }
        protected override string GetDescription()
        {
            return SaveInfo.BuildSpaceStationDesc;
        }
        protected override string GetNotes()
        {
            if (expandMode)
                return string.Format("Dock new expansion modules to {0} ({1}). Multi-launch assembly is supported: {2}.",
                    string.IsNullOrEmpty(expandTargetName) ? "the target station" : expandTargetName,
                    targetBody != null ? targetBody.bodyName : "Target",
                    expandSummary);
            return Localizer.Format("Build Space Station In Orbit Of " + targetBody.bodyName + " That can support " + EmptycrewAmount + " crew! Bringing extra crew capacity pays an Over-Capacity Bonus (+$5,000 Funds & +1 Rep per extra seat, scaled by planet weight, up to 2x required seats).");
        }
        protected override string GetSynopsys()
        {
            if (expandMode)
                return string.Format("Expand {0} around {1} by adding: {2}. Progress is measured as net additions above the station's baseline at acceptance.",
                    string.IsNullOrEmpty(expandTargetName) ? "the target station" : expandTargetName,
                    targetBody != null ? targetBody.bodyName : "Target",
                    expandSummary);
            return Localizer.Format("We have accepted your contract to build a space station that can support " + EmptycrewAmount + " crew in orbit of " + targetBody.bodyName + ". Extra habitation modules beyond " + EmptycrewAmount + " seats earn an Over-Capacity Bonus (capped at +" + (EmptycrewAmount * 2) + " extra seats).");
        }

        // MC3-REVIEW: Award capped Over-Capacity Bonus when station completes with more crew seats than requested.
        protected override void OnCompleted()
        {
            base.OnCompleted();
            if (overCapacityAwarded || expandMode)
                return;

            Vessel v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            if (v == null)
                return;

            int actualSeats = v.GetCrewCapacity();
            int extraSeats = Math.Max(0, actualSeats - EmptycrewAmount);
            int maxBonusSeats = Math.Max(1, EmptycrewAmount * 2);
            int cappedExtraSeats = Math.Min(extraSeats, maxBonusSeats);
            if (cappedExtraSeats <= 0)
                return;

            overCapacityAwarded = true;
            awardedExtraSeats = cappedExtraSeats;

            float bodyWeight = (GameVariables.Instance != null && targetBody != null)
                ? Math.Max(1f, GameVariables.Instance.GetContractDestinationWeight(targetBody))
                : 1f;
            float payMult = GetPayoutMultiplier();

            awardedBonusFunds = Math.Round(5000.0 * cappedExtraSeats * bodyWeight * payMult);
            awardedBonusRep = (float)Math.Round(1.0 * cappedExtraSeats * bodyWeight, 1);

            if (HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER)
            {
                if (Funding.Instance != null && awardedBonusFunds > 0)
                    Funding.Instance.AddFunds(awardedBonusFunds, TransactionReasons.ContractReward);
                if (Reputation.Instance != null && awardedBonusRep > 0f)
                    Reputation.Instance.AddReputation(awardedBonusRep, TransactionReasons.ContractReward);
            }

            string capNote = extraSeats > cappedExtraSeats
                ? string.Format(" (capped at +{0})", cappedExtraSeats)
                : string.Empty;
            ScreenMessages.PostScreenMessage(
                string.Format("Station Over-Capacity Bonus: +{0} extra seats{1} (+${2:N0} Funds, +{3:0.#} Rep)!",
                    extraSeats, capNote, awardedBonusFunds, awardedBonusRep),
                8f,
                ScreenMessageStyle.UPPER_CENTER);
        }

        protected override string GetCustomCompletedMessage()
        {
            if (overCapacityAwarded && awardedExtraSeats > 0)
            {
                return string.Format(
                    "We are impressed with the station you have built! Over-Capacity Bonus awarded for +{0} extra crew seats: +${1:N0} Funds, +{2:0.#} Rep.",
                    awardedExtraSeats, awardedBonusFunds, awardedBonusRep);
            }
            return Localizer.Format("We are impressed with the station you have built.  Good Job!");
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref ContractPlayerName, "Woops Defaults Loaded Error", ContractPlayerName, "contractplayername");
            Tools.ContractLoadCheck(node, ref EmptycrewAmount, 1, EmptycrewAmount, "crew");
            Tools.ContractLoadCheck(node, ref CTitle, "Defaults Loaded Error", CTitle, "ctitle");
            Tools.ContractLoadCheck(node, ref overCapacityAwarded, false, overCapacityAwarded, "overCapacityAwarded");
            Tools.ContractLoadCheck(node, ref expandMode, false, expandMode, "expandMode");
            Tools.ContractLoadCheck(node, ref expandTargetName, string.Empty, expandTargetName, "expandTargetName");
            Tools.ContractLoadCheck(node, ref expandSummary, string.Empty, expandSummary, "expandSummary");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            Debug.LogWarning("Custom Land Orbit Saved as " + bodyID);
            node.AddValue("targetBody", bodyID);
            node.AddValue("contractplayername", ContractPlayerName);
            node.AddValue("crew", EmptycrewAmount);
            node.AddValue("ctitle", CTitle);
            node.AddValue("overCapacityAwarded", overCapacityAwarded);
            node.AddValue("expandMode", expandMode);
            node.AddValue("expandTargetName", expandTargetName ?? string.Empty);
            node.AddValue("expandSummary", expandSummary ?? string.Empty);
        }
    }
    #endregion
}
