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
    #region Custom Landing/Orbit Contract
    public class CustomLandingOrbit : CustomContractBase
    {
        CelestialBody targetBody = null;
        public string ContractPlayerName;
        public int crewAmount, touristCount, totalContracts, TotalFinished;
        public string CTitle = Localizer.Format("#autoLOC_MCE2_Custom_Land_Orbit_Contract_Title_Set") + " ";
        public bool StartOrbitLand = false;
        ContractParameter Orbit1, Land2, crew1;

        protected override bool LegacyPendingFlag
        {
            get => SaveInfo.OrbitLandingOn;
            set => SaveInfo.OrbitLandingOn = value;
        }

        protected override string NotificationTitle => ContractPlayerName;

        protected override bool GenerateCustom()
        {
            totalContracts = GetCurrentInstanceCount();
            TotalFinished = GetCompletedInstanceCount();

            SaveInfo.EnsureLandingOrbitDefaults();
            targetBody = Tools.GetSafeBody(SaveInfo.LandingOrbitIDX);
            if (targetBody == null)
            {
                Log.Error("Could not find TargetBody for Custom Landing Orbit contract!!");
                return false;
            }

            ContractPlayerName = SaveInfo.LandingOrbitName;
            touristCount = SaveInfo.OrbitAllowCivs ? Math.Max(0, Math.Min(6, SaveInfo.LandingOrbitCivilians)) : 0;
            crewAmount = touristCount > 0 ? Math.Max(0, SaveInfo.LandingOrbitCrew) : Math.Max(1, SaveInfo.LandingOrbitCrew);
            if (SaveInfo.IsOrbitOrLanding)
            {
                this.Orbit1 = this.AddParameter(new Contracts.Parameters.EnterOrbit(targetBody));
                Orbit1.SetFunds(2000 * Math.Max(1, crewAmount + touristCount), 2000, targetBody);
                Orbit1.SetReputation(3 * Math.Max(1, crewAmount + touristCount), targetBody);
            }

            else
            {
                this.Land2 = this.AddParameter(new Contracts.Parameters.LandOnBody(targetBody));
                Land2.SetFunds(1200 * Math.Max(1, crewAmount + touristCount), targetBody);
                Land2.SetReputation(1 * Math.Max(1, crewAmount + touristCount), targetBody);
            }
            crew1 = this.AddParameter(new GetCrewCount(crewAmount), null);
            crew1.SetFunds(1000 * crewAmount, targetBody);
            crew1.SetReputation(1 * crewAmount, targetBody);
            this.AddParameter(new Contracts.Parameters.KerbalDeaths(0));

            if (touristCount > 0)
            {
                SaveInfo.TourisNames.Clear();
                Tools.CivilianName();
                int test = 1;

                if (SaveInfo.IsOrbitOrLanding == true)
                {
                    foreach (string name in SaveInfo.TourisNames)
                    {
                        if (test <= touristCount)
                        {

                            FinePrint.Contracts.Parameters.KerbalTourParameter Kerbaltour = new FinePrint.Contracts.Parameters.KerbalTourParameter(name, ProtoCrewMember.Gender.Male);
                            this.AddParameter(Kerbaltour);
                            Kerbaltour.AddParameter(new FinePrint.Contracts.Parameters.KerbalDestinationParameter(targetBody, FlightLog.EntryType.Orbit, name));
                            Kerbaltour.SetFunds(Tools.FloatRandomNumber(7000, 17000), targetBody);
                            Kerbaltour.AddParameter(new LandOnBody(Planetarium.fetch.Home));
                            test++;
                        }
                    }
                }
                else
                {
                    foreach (string name in SaveInfo.TourisNames)
                    {
                        if (test <= touristCount)
                        {

                            FinePrint.Contracts.Parameters.KerbalTourParameter Kerbaltour = new FinePrint.Contracts.Parameters.KerbalTourParameter(name, ProtoCrewMember.Gender.Male);
                            this.AddParameter(Kerbaltour);
                            Kerbaltour.AddParameter(new FinePrint.Contracts.Parameters.KerbalDestinationParameter(targetBody, FlightLog.EntryType.Land, name));
                            Kerbaltour.SetFunds(Tools.FloatRandomNumber(8000, 18500), targetBody);
                            Kerbaltour.AddParameter(new LandOnBody(Planetarium.fetch.Home));
                            test++;
                        }
                    }
                }


            }

            base.SetExpiry(15f, 40f);
            base.SetDeadlineYears(700, targetBody);
            base.SetReputation(15f, 30f, targetBody);
            base.SetFunds(10000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 62000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, 62000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);

            return true;
        }

        protected override void OnCustomAccepted()
        {
            if (touristCount > 0)
            {
                if (SaveInfo.TourisNames.Count == 0)
                    Tools.CivilianName();
                Tools.SpawnCivilianKerbMCE(touristCount);
            }
        }
        protected override void OnCancelled()
        {
            Tools.CivilianGoHome();
        }

        protected override void OnFailed()
        {
            Tools.CivilianGoHome();
        }

        protected override void OnOfferExpired()
        {
            Tools.CivilianGoHome();
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000265") + " " + crewAmount + " " + Localizer.Format("#autoLOC_MissionController2_1000266") + targetBody.bodyName + this.MissionSeed.ToString();		// #autoLOC_MissionController2_1000265 = Land Or Orbit 		// #autoLOC_MissionController2_1000266 =  Over 
        }
        protected override string GetTitle()
        {
            return ContractPlayerName;
        }
        protected override string GetDescription()
        {
            return SaveInfo.LandingOrbitDesc;
        }
        protected override string GetNotes()
        {
            return Localizer.Format("#autoLOC_MCE2_Custom_Land_Orbit_Contract_GetNotes_Set");
        }
        protected override string GetSynopsys()
        {
            return Localizer.Format("#autoLOC_MCE2_Custom_Land_Orbit_Contract_ContractDescription_Set");
        }

        protected override string GetCustomCompletedMessage()
        {
            Tools.CivilianGoHome();
            return Localizer.Format("#autoLOC_MCE2_Custom_Land_Orbit_Contract_ContractCompleted_Victory");
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref ContractPlayerName, "Woops Defaults Loaded Error", ContractPlayerName, "contractplayername");
            Tools.ContractLoadCheck(node, ref crewAmount, 1, crewAmount, "crew");
            Tools.ContractLoadCheck(node, ref touristCount, 0, touristCount, "touristcount");
            Tools.ContractLoadCheck(node, ref CTitle, "Defaults Loaded Error", CTitle, "ctitle");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            Debug.LogWarning("Custom Land Orbit Saved as " + bodyID);
            node.AddValue("targetBody", bodyID);
            node.AddValue("contractplayername", ContractPlayerName);
            node.AddValue("crew", crewAmount);
            node.AddValue("touristcount", touristCount);
            node.AddValue("ctitle", CTitle);
        }
    }
    #endregion
}
