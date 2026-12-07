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

        // MC3-REVIEW: Gate Landing / Orbit custom contracts behind Survivability (first landing struts).
        protected override string RequiredTechNode => "survivability";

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
                            if (Planetarium.fetch == null || !targetBody.Equals(Planetarium.fetch.Home))
                                Kerbaltour.AddParameter(new LandOnBody(Planetarium.fetch.Home));
                            test++;
                        }
                    }
                }


            }

            base.SetExpiry(15f, 40f);
            base.SetDeadlineYears(700, targetBody);
            base.SetReputation(15f, 30f, targetBody);
            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            base.SetFunds(10000 * payMult, 62000 * payMult, 62000 * payMult, targetBody);

            // MC3-REVIEW: Optional Suborbital / Orbit / Deep Space bonus tiers for Kerbin Surface Landing missions.
            if (!SaveInfo.IsOrbitOrLanding && Planetarium.fetch != null && targetBody.Equals(Planetarium.fetch.Home))
            {
                float seatScale = 1f + (touristCount * 0.5f);
                ContractParameter subBonus = this.AddParameter(new KerbinFlightBonusGoal(KerbinFlightBonusTier.Suborbital));
                subBonus.Optional = true;
                subBonus.SetFunds(4000f * seatScale * payMult, targetBody);
                subBonus.SetReputation(2f, targetBody);

                ContractParameter orbBonus = this.AddParameter(new KerbinFlightBonusGoal(KerbinFlightBonusTier.Orbit));
                orbBonus.Optional = true;
                orbBonus.SetFunds(10000f * seatScale * payMult, targetBody);
                orbBonus.SetReputation(5f, targetBody);

                ContractParameter deepBonus = this.AddParameter(new KerbinFlightBonusGoal(KerbinFlightBonusTier.DeepSpace));
                deepBonus.Optional = true;
                deepBonus.SetFunds(22000f * seatScale * payMult, targetBody);
                deepBonus.SetReputation(10f, targetBody);
            }

            return true;
        }

        // MC3-REVIEW: Ensure contract completes as soon as all non-optional parameters are Complete
        // (e.g. when KerbalTourParameter completes during VesselRecovery in Space Center with Optional bonuses still incomplete).
        protected override void OnParameterStateChange(ContractParameter p)
        {
            base.OnParameterStateChange(p);
            if (this.ContractState != State.Active)
                return;

            for (int i = 0; i < this.ParameterCount; i++)
            {
                ContractParameter cp = this.GetParameter(i);
                if (cp != null && !cp.Optional && cp.State != ParameterState.Complete)
                    return;
            }
            this.Complete();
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
            return Tools.AppendBodyIfMissing(ContractPlayerName, targetBody);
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

            string sponsor = agent != null && !string.IsNullOrEmpty(agent.Title)
                ? agent.Title
                : (agent != null && !string.IsNullOrEmpty(agent.Name) ? agent.Name : "Mission Control");
            string bodyName = targetBody != null ? targetBody.bodyName : "the target";

            int highestBonus = -1;
            foreach (ContractParameter p in this.AllParameters)
            {
                if (p is KerbinFlightBonusGoal bonus && bonus.State == ParameterState.Complete)
                    highestBonus = Math.Max(highestBonus, bonus.TierValue);
            }

            string header = string.Format("{0} thanks you and your crew for a successful expedition to {1}!", sponsor, bodyName);
            string extra;
            if (touristCount > 0)
            {
                switch (highestBonus)
                {
                    case (int)KerbinFlightBonusTier.DeepSpace:
                        extra = "\"We could see the entire curve of " + bodyName + " from High Orbit—worth every single fund!\" — Your VIP passengers";
                        break;
                    case (int)KerbinFlightBonusTier.Orbit:
                        extra = "\"Floating weightless in orbit was the trip of a lifetime—thank you for the extra boost!\" — Your VIP passengers";
                        break;
                    case (int)KerbinFlightBonusTier.Suborbital:
                        extra = "\"Touching the edge of space and seeing the stars in broad daylight was unforgettable!\" — Your VIP passengers";
                        break;
                    default:
                        extra = "\"Smooth flight and a safe touchdown—we'll definitely fly with your program again!\" — Your VIP passengers";
                        break;
                }
            }
            else
            {
                switch (highestBonus)
                {
                    case (int)KerbinFlightBonusTier.DeepSpace:
                        extra = "Pushing all the way into High Orbit exceeded every mission expectation.";
                        break;
                    case (int)KerbinFlightBonusTier.Orbit:
                        extra = "Achieving full orbit earned top marks from the sponsor.";
                        break;
                    case (int)KerbinFlightBonusTier.Suborbital:
                        extra = "Clearing the atmosphere for a suborbital hop earned a nice mission bonus.";
                        break;
                    default:
                        extra = "Everything went by the book and all crew returned safely.";
                        break;
                }
            }

            return header + "\n\n" + extra;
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
