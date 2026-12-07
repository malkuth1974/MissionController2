using System;
using Contracts;
using Contracts.Parameters;
using MissionControllerEC.MCEParameters;

namespace MissionControllerEC.MCEContracts
{
    /// <summary>
    /// Custom Planetary Sample Return contract supporting any non-home solid celestial body
    /// in either Crewed Lander mode or cheaper Automated Probe mode.
    /// </summary>
    public class CustomSampleReturn : CustomContractBase
    {
        public CelestialBody targetBody;
        public string contractPlayerName = "Mun Sample Return";
        public string contractDesc = string.Empty;
        public bool isAutomated;
        public int crewCount = 1;

        protected override string RequiredTechNode => "survivability";

        protected override bool LegacyPendingFlag
        {
            get => SaveInfo.SampleReturnOn;
            set => SaveInfo.SampleReturnOn = value;
        }

        protected override string NotificationTitle => contractPlayerName;

        protected override bool GenerateCustom()
        {
            SaveInfo.EnsureSampleReturnDefaults();
            targetBody = Tools.GetSafeBody(SaveInfo.SampleReturnBodyIDX);
            CelestialBody homeBody = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            if (targetBody == null || targetBody == homeBody || !targetBody.hasSolidSurface || targetBody.isStar)
                return false;

            isAutomated = SaveInfo.SampleReturnAutomated;
            crewCount = isAutomated ? 0 : Math.Max(1, SaveInfo.SampleReturnCrew);
            contractPlayerName = SaveInfo.SampleReturnName;
            contractDesc = SaveInfo.SampleReturnDesc;

            float payMult = HighLogic.CurrentGame != null && HighLogic.CurrentGame.Parameters != null
                ? HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult
                : 1f;

            ContractParameter landTarget = AddParameter(new LandingParameters(targetBody, true), null);
            landTarget.DisableOnStateChange = true;
            landTarget.SetFunds((isAutomated ? 3500f : 5000f) * payMult, targetBody);
            landTarget.SetReputation(isAutomated ? 3f : 5f, targetBody);

            ContractParameter sampleScience = AddParameter(new RecoverSurfaceSample(targetBody), null);
            sampleScience.DisableOnStateChange = true;
            sampleScience.SetFunds((isAutomated ? 4500f : 6500f) * payMult, targetBody);
            sampleScience.SetScience(isAutomated ? 2f : 4f, targetBody);

            if (homeBody != null)
            {
                ContractParameter returnHome = AddParameter(new LandingParameters(homeBody, true, true), null);
                returnHome.DisableOnStateChange = true;
                returnHome.SetFunds((isAutomated ? 3500f : 5000f) * payMult, homeBody);
                returnHome.SetReputation(isAutomated ? 2f : 4f, homeBody);
            }

            AddParameter(new GetCrewCount(crewCount), null);
            if (!isAutomated)
                AddParameter(new KerbalDeaths(0), null);

            SetExpiry(3f, 12f);
            SetDeadlineYears(3f, targetBody);

            if (isAutomated)
            {
                SetReputation(14f, 26f, targetBody);
                SetFunds(9000f * payMult, 54000f * payMult, 54000f * payMult, targetBody);
            }
            else
            {
                SetReputation(18f, 32f, targetBody);
                SetFunds(12000f * payMult, 72000f * payMult, 72000f * payMult, targetBody);
            }

            return true;
        }

        protected override string GetHashString()
        {
            return "SampleReturn_" + (targetBody != null ? targetBody.bodyName : "None") + "_" + (isAutomated ? "Auto" : "Crew") + "_" + MissionSeed;
        }

        protected override string GetTitle()
        {
            if (!string.IsNullOrEmpty(contractPlayerName))
                return Tools.AppendBodyIfMissing(contractPlayerName, targetBody);
            return Tools.GetCleanBodyName(targetBody) + " Sample Return";
        }

        protected override string GetDescription()
        {
            if (!string.IsNullOrEmpty(contractDesc))
                return contractDesc;

            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            string homeName = Planetarium.fetch != null && Planetarium.fetch.Home != null ? Planetarium.fetch.Home.bodyName : "Kerbin";
            return isAutomated
                ? string.Format("Land an uncrewed automated probe on {0}, gather surface science, and return the sample safely to {1}.", bodyName, homeName)
                : string.Format("Send a crewed expedition to {0}, gather surface samples, and return safely to {1}.", bodyName, homeName);
        }

        protected override string GetNotes()
        {
            return isAutomated
                ? "Vessel must be launched after accepting this contract. Run a surface experiment (e.g. Mystery Goo or Science Jr.) on the target body, then return and RECOVER the vessel. Transmitting science does not count."
                : "Vessel must be launched after accepting this contract. Collect a surface sample on the target body (EVA report, Goo or Science Jr.), then return and RECOVER the vessel. Transmitting science does not count.";
        }

        protected override string GetSynopsys()
        {
            // Synopsis must differ from the description (KSP shows both in the briefing).
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            string homeName = Planetarium.fetch != null && Planetarium.fetch.Home != null ? Planetarium.fetch.Home.bodyName : "Kerbin";
            return isAutomated
                ? string.Format("Mode: Automated Probe (0 crew). Touch down on {0}, collect science, and bring it home to {1}.", bodyName, homeName)
                : string.Format("Mode: Crewed Lander ({0} crew). Touch down on {1}, collect samples, and bring them home to {2}.", crewCount, bodyName, homeName);
        }

        protected override string GetCustomCompletedMessage()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            return string.Format("Sample return from {0} confirmed! Science teams are analyzing the recovered material now.", bodyName);
        }

        protected override void OnLoad(ConfigNode node)
        {
            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            Tools.ContractLoadCheck(node, ref targetBody, home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref contractPlayerName, "Sample Return Mission", contractPlayerName, "contractplayername");
            Tools.ContractLoadCheck(node, ref contractDesc, string.Empty, contractDesc, "contractdesc");
            Tools.ContractLoadCheck(node, ref isAutomated, false, isAutomated, "automated");
            Tools.ContractLoadCheck(node, ref crewCount, 1, crewCount, "crew");
        }

        protected override void OnSave(ConfigNode node)
        {
            int bodyId = targetBody != null ? targetBody.flightGlobalsIndex : 2;
            node.AddValue("targetBody", bodyId);
            node.AddValue("contractplayername", contractPlayerName ?? "Sample Return Mission");
            node.AddValue("contractdesc", contractDesc ?? string.Empty);
            node.AddValue("automated", isAutomated);
            node.AddValue("crew", crewCount);
        }
    }
}
