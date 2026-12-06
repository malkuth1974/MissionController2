using System;
using Contracts;
using KSP.Localization;
using KSP.UI.Screens;
using MissionControllerEC.MCEParameters;
using System.Linq;
using static SpaceCenterCrew;

namespace MissionControllerEC.MCEContracts
{
    #region Build ComSat Network
    public class BuildComNetwork : CustomContractBase
    {
        CelestialBody targetBody = null;
        public double MinOrb, MaxOrb, contractAOP;
        public string ContractPlayerName;
        public string partName = "Repair Panel";
        public bool StartNetwork;
        public int totalContracts, TotalFinished, crewCount = 0, partAmount = 1;
        ContractParameter Orbittime;
        public double sattime;

        // Optional Constellation Phasing state (Stage 1: 15-min lock to anchor satellite).
        private bool usePhase;
        private uint anchorPersistentId;
        private string anchorName = "Anchor Satellite";
        private double phaseDeg = 180.0;

        protected override string RequiredTechNode => "advFlightControl";

        protected override bool LegacyPendingFlag
        {
            get => SaveInfo.ComSatContractOn;
            set => SaveInfo.ComSatContractOn = value;
        }

        protected override string NotificationTitle => ContractPlayerName;

        protected override bool GenerateCustom()
        {
            totalContracts = GetCurrentInstanceCount();
            TotalFinished = GetCompletedInstanceCount();
            bool parttechUnlock = ResearchAndDevelopment.GetTechnologyState("advConstruction") == RDTech.State.Available;
            targetBody = Tools.GetSafeBody(SaveInfo.comSatBodyName);
            if (targetBody == null)
            {
                return false;
            }
            SaveInfo.EnsureComSatDefaults();
            ContractPlayerName = SaveInfo.ComSatContractName;
            MinOrb = Math.Max(-180, Math.Min(180, SaveInfo.comSatminOrbital));
            MaxOrb = Math.Max(targetBody.atmosphereDepth + 1000, SaveInfo.comSatmaxOrbital);
            usePhase = SaveInfo.comSatUsePhase;
            anchorPersistentId = SaveInfo.comSatAnchorPersistentId;
            anchorName = SaveInfo.comSatAnchorName ?? "Anchor Satellite";
            phaseDeg = SaveInfo.comSatPhaseDeg;
            // MC3-REVIEW: (Lesson Learned / Dev Find) With Stock Alarm Clock + KAC support, ComSat hold timers
            // can span 2 to 15 Kerbin days (43,200s - 324,000s) and scale payout via ConvertDays().
            sattime = Tools.RandomNumber(43200, 324000);
            double timemultiplier = Tools.ConvertDays(sattime);

            this.Orbittime = this.AddParameter(new TimeCountdownOrbits(targetBody, sattime, true), null);
            Orbittime.SetFunds(Tools.RandomNumber(600, 900) * (float)timemultiplier, targetBody);
            Orbittime.SetReputation(3, targetBody);

            double semiMajorAxis = targetBody.Radius + MaxOrb;
            double ecc = 0.0;
            double inc = MinOrb;
            double lan = Math.Abs(inc) > 1.0 ? Math.Abs(MissionSeed % 360) : 0.0;
            double argPe = 0.0;

            // When Constellation Phasing is enabled, match the anchor satellite's exact orbital plane
            // so the stock SpecificOrbitParameter ring passes directly through the anchor & Ghost Slot.
            if (usePhase && anchorPersistentId != 0)
            {
                Vessel anchor = PhaseAngleParameter.FindVesselByPersistentId(anchorPersistentId);
                if (anchor != null && anchor.orbit != null && anchor.orbit.referenceBody == targetBody)
                {
                    semiMajorAxis = anchor.orbit.semiMajorAxis;
                    ecc = anchor.orbit.eccentricity;
                    inc = anchor.orbit.inclination;
                    lan = anchor.orbit.LAN;
                    argPe = anchor.orbit.argumentOfPeriapsis;
                }
            }

            FinePrint.Utilities.OrbitType orbitType = Math.Abs(inc) >= 75.0 && Math.Abs(inc) <= 105.0
                ? FinePrint.Utilities.OrbitType.POLAR
                : (Math.Abs(inc) <= 5.0 || Math.Abs(inc) >= 175.0 ? FinePrint.Utilities.OrbitType.EQUATORIAL : FinePrint.Utilities.OrbitType.RANDOM);
            this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(
                orbitType, inc, ecc, semiMajorAxis, lan, argPe, 0.0, 0.0, targetBody, 4), null);

            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            if (usePhase && anchorPersistentId != 0)
            {
                ContractParameter phaseParam = this.AddParameter(
                    new PhaseAngleParameter(targetBody, anchorPersistentId, anchorName, phaseDeg), null);
                phaseParam.DisableOnStateChange = true;
                phaseParam.SetFunds(6000f * payMult, targetBody);
                phaseParam.SetReputation(4f, targetBody);
            }
            Tools.TryAddOptionalRepairPanel(this, targetBody);
            this.AddParameter(new GetCrewCount(crewCount), null);
            base.SetExpiry(3f, 15f);
            base.SetDeadlineYears(1f, targetBody);
            base.SetReputation(15f, 25f, targetBody);
            base.SetFunds(8000f * payMult, (48000f + (usePhase ? 10000f : 0f)) * payMult, 48000f * payMult, targetBody);
            return true;
        }

        protected override string GetHashString()
        {
            return targetBody.bodyName + MaxOrb + MinOrb + " - Total Done: " + TotalFinished + this.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return ContractPlayerName + " " + targetBody.bodyName;
        }
        protected override string GetDescription()
        {

            return Localizer.Format("#autoLOC_MCE2_Custom_Land_Orbit_Contract_ContractDescription_Set");		// #autoLOC_MissionController2_1000267 = This is a ComSat Network contract, you have control over when these missions are available and what their orbital periods are, you can set this up in the MCE Infomation icon tab located top right \n corner of the screen while in Space Center View.  Please note that settings will not take effect until at least 1 cycle of contracts has passed.  If you don't see your settings cancel out the offered contract! \n\n All ComSat Information is stored inside the Mission Controller Config File and will pass on to other save files
        }
        protected override string GetNotes()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000268");		// #autoLOC_MissionController2_1000268 = Vessel must be a new vessel launched after accepting this contract!
        }
        protected override string GetSynopsys()
        {
            return SaveInfo.SatelliteConDesc;
        }

        protected override string GetCustomCompletedMessage()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000270") + " " + targetBody.bodyName + Localizer.Format("#autoLOC_MissionController2_1000271");
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref sattime, 1000, sattime, "Time");
            Tools.ContractLoadCheck(node, ref MaxOrb, 71000, MaxOrb, "aPa");
            Tools.ContractLoadCheck(node, ref MinOrb, 70500, MinOrb, "pEa");
            Tools.ContractLoadCheck(node, ref crewCount, 1, crewCount, "crewcount");
            Tools.ContractLoadCheck(node, ref partAmount, 1, partAmount, "partamount");
            Tools.ContractLoadCheck(node, ref partName, "Repair Panel", partName, "partname");
            Tools.ContractLoadCheck(node, ref ContractPlayerName, "Woops Defaults Loaded Error", ContractPlayerName, "contractplayername");
            Tools.ContractLoadCheck(node, ref contractAOP, 50, contractAOP, "contractAOP");
            Tools.ContractLoadCheck(node, ref usePhase, false, usePhase, "usePhase");
            if (!uint.TryParse(node.GetValue("anchorPersistentId"), out anchorPersistentId))
                anchorPersistentId = 0;
            Tools.ContractLoadCheck(node, ref anchorName, "Anchor Satellite", anchorName, "anchorName");
            Tools.ContractLoadCheck(node, ref phaseDeg, 180.0, phaseDeg, "phaseDeg");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            double ApAID = MaxOrb;
            node.AddValue("aPa", ApAID);
            double PeAID = MinOrb;
            node.AddValue("pEa", PeAID);
            node.AddValue("crewcount", crewCount);
            node.AddValue("partamount", partAmount);
            node.AddValue("partname", partName);
            node.AddValue("contractplayername", ContractPlayerName);
            node.AddValue("contractAOP", contractAOP);
            node.AddValue("Time", sattime);
            node.AddValue("usePhase", usePhase);
            node.AddValue("anchorPersistentId", anchorPersistentId);
            node.AddValue("anchorName", anchorName ?? "Anchor Satellite");
            node.AddValue("phaseDeg", phaseDeg);
        }
    }
    #endregion
}
