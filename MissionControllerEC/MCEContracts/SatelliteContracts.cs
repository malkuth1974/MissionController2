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
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEContracts
{
    public class MCE_Satellite_Contracts : Contract
    {
        #region fields
        //MissionControllerEC mc; // = new MissionControllerEC();
        CelestialBody targetBody = Planetarium.fetch.Home;            
        public int crewCount = 0, partAmount = 1, scipartamount = 1, scipartcount = 1, trackStationNumber = 0, PolarStationNumber = 0;
        public bool techUnlocked = false;
        public float frequency = 0, moduletype = 0;
        public string partName = "Repair Panel";
        public string SatTypeName = "Communications";
        public string TOSName = Localizer.Format("#autoLOC_MissionController2_1000095");              		// #autoLOC_MissionController2_1000095 = We need this amount of time to conduct our studies\n 
        public int totalContracts, TotalFinished;
        public string StationName = "None";
        public string satType = "None";
        public string satStoryDef = "none";
        public string contractNotes = "none";
        public string satTitlestring = "none";
        public string contractSynops = "none";
        #endregion

        public  MCE_Satellite_Contracts()
        {
        }
#region switch 1      
        public void SatTypeValue()
        {
            switch (SaveInfo.SatelliteTypeChoice)
            {
                case 0:
                    satType = "Communications";
                    TOSName = Localizer.Format("#autoLOC_MissionController2_1000096");
                    satStoryDef = Localizer.Format("#autoLOC_MissionController2_1000097") +
                                  Localizer.Format("#autoLOC_MissionController2_1000098") +
                                  Localizer.Format("#autoLOC_MissionController2_1000099");
                    contractNotes = Localizer.Format("#autoLOC_MissionController2_1000100");
                    contractSynops = Localizer.Format("#autoLOC_MissionController2_1000101") +
                                     Localizer.Format("#autoLOC_MissionController2_1000102") +
                                     Localizer.Format("#autoLOC_MissionController2_1000103");
                    break;
                case 1:
                    satType = "Weather";
                    TOSName = Localizer.Format("#autoLOC_MissionController2_1000104");
                    satStoryDef = Localizer.Format("#autoLOC_MissionController2_1000105") +
                                  Localizer.Format("#autoLOC_MissionController2_1000106");
                    contractNotes = Localizer.Format("#autoLOC_MissionController2_1000107");
                    contractSynops = Localizer.Format("#autoLOC_MissionController2_1000108") +
                                     Localizer.Format("#autoLOC_MissionController2_1000109") +
                                     Localizer.Format("#autoLOC_MissionController2_1000110");
                    break;
                case 2:
                    satType = "Navigational";
                    TOSName = Localizer.Format("#autoLOC_MissionController2_1000111");
                    satStoryDef = Localizer.Format("#autoLOC_MissionController2_1000112") +
                                  Localizer.Format("#autoLOC_MissionController2_1000113") +
                                  Localizer.Format("#autoLOC_MissionController2_1000114") +
                                  Localizer.Format("#autoLOC_MissionController2_1000115");
                    contractNotes = Localizer.Format("#autoLOC_MissionController2_1000117");
                    contractSynops = Localizer.Format("#autoLOC_MissionController2_1000118") +
                                     Localizer.Format("#autoLOC_MissionController2_1000119") +
                                     Localizer.Format("#autoLOC_MissionController2_1000120");
                    break;
                case 3:
                    satType = "Research";
                    TOSName = Localizer.Format("#autoLOC_MissionController2_1000121");
                    satStoryDef = Localizer.Format("#autoLOC_MissionController2_1000122");
                    contractNotes = Localizer.Format("#autoLOC_MissionController2_1000123");
                    contractSynops = Localizer.Format("#autoLOC_MissionController2_1000124") +
                                     Localizer.Format("#autoLOC_MissionController2_1000125") +
                                     Localizer.Format("#autoLOC_MissionController2_1000126");
                    break;
                case 4:
                    satType = "Network Communications";
                    TOSName = Localizer.Format("#autoLOC_MissionController2_1000127");
                    satStoryDef = Localizer.Format("#autoLOC_MissionController2_1000128") +
                                  Localizer.Format("#autoLOC_MissionController2_1000129");
                    contractNotes = Localizer.Format("#autoLOC_MissionController2_1000130") +
                                    Localizer.Format("#autoLOC_MissionController2_1000131") +
                                    Localizer.Format("#autoLOC_MissionController2_1000132") +
                                    Localizer.Format("#autoLOC_MissionController2_1000133");
                    contractSynops = Localizer.Format("#autoLOC_MissionController2_1000134");
                    break;
                case 5:
                    satType = "Network Navigation System";
                    TOSName = Localizer.Format("#autoLOC_MissionController2_1000135");
                    satStoryDef = Localizer.Format("#autoLOC_MissionController2_1000136") +
                                  Localizer.Format("#autoLOC_MissionController2_1000137");
                    contractNotes = Localizer.Format("#autoLOC_MissionController2_1000138") +
                                    Localizer.Format("#autoLOC_MissionController2_1000139") +
                                    Localizer.Format("#autoLOC_MissionController2_1000140") +
                                    Localizer.Format("#autoLOC_MissionController2_1000141");
                    contractSynops = Localizer.Format("#autoLOC_MissionController2_1000142");
                    break;
            }
        }
#endregion
#region Switch 2
        public void SetTrackStationNumber(int value)
        {
            switch (value)
            {
                case 1:
                    trackStationNumber = -74;
                    PolarStationNumber = 0;
                    StationName = "Kerbal Space Center";
                    break;
                case 2:
                    trackStationNumber = 16;
                    PolarStationNumber = 0;
                    StationName = "East Shore Station";
                    break;
                case 3:
                    trackStationNumber = 106;
                    PolarStationNumber = 0;
                    StationName = "Heart Station";
                    break;
                case 4:
                    trackStationNumber = -164;
                    PolarStationNumber = 0;
                    StationName = "Crater Station";
                    break;
                case 5:
                    trackStationNumber = 0;
                    PolarStationNumber = 89;
                    StationName = "North Pole Station";
                    break;
                case 6:
                    trackStationNumber = 0;
                    PolarStationNumber = -89;
                    StationName = "South Pole Station";
                    break;
                default:
                    trackStationNumber = 106;
                    break;
            }
        }
#endregion
#region ContractGenerate
        ContractParameter OnDestroy;
        
        protected override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight) { return false; }
            if (!HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().SatelliteContracts)
            {
                return false;
            }
            totalContracts = ContractSystem.Instance.GetCurrentContracts<MCE_Satellite_Contracts>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<MCE_Satellite_Contracts>().Count();

            if (totalContracts >= HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().SatelliteContractNumbers)
            {
                return false;
            }
            
            //New random Planet the contract will select.. It checks first to see if player has visited.. If not cannont get a Sat contract to planet until you do.
            int randomTargetBody;
            randomTargetBody = Tools.RandomNumber(1, 100);
            if (randomTargetBody > HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCESatOwPercentChance)  // Higher the number the Lower chance to get a planet other than kerbin
            {
                targetBody = GetUnreachedTargets();
                if (targetBody == null)
                {
                    //Debug.LogWarning("Orbital Research Has No Valid Target bodies contract rejected");
                    return false;  //Just incase something bad happens and doesn't match contract is terminated and won't generate.
                }
            }
            //Setting up the ground stations (random)
            int stationNumber = SaveInfo.rnd.Next(1, 5);
            SetTrackStationNumber(stationNumber);
            MissionControllerEC.CheckRandomSatelliteContractTypes();
            
            //Just checking to make sure the player has the Tech to do these contracts.
            bool parttechUnlock = ResearchAndDevelopment.GetTechnologyState("advConstruction") == RDTech.State.Available;
            
            // Setting up the Satellite types/Freq
            SatTypeValue();
            int frequencyTest = SaveInfo.rnd.Next(12, 40);
            frequency = (float)frequencyTest - .5f;
            moduletype = 1f;

            //Just the random seed number used for Orbits in fineprint.. Effects Random Nubmers for Altitudes...
            //Random Diffuculty for alltitude.

            //Finding the Min Orbit Height for the Contract payout later.
            double minSMA = FinePrint.Utilities.CelestialUtilities.GetMinimumOrbitalDistance(targetBody, 2f);  
            
            //Build New orbits Using KSP Build Orbits.. Simple inclanations becuase of ground stations           
            Orbit o = FinePrint.Utilities.OrbitUtilities.GenerateOrbit(MissionSeed, targetBody, FinePrint.Utilities.OrbitType.EQUATORIAL,.1, 0, 0);
            //Using Fineprint to double check its own calculations.
            FinePrint.Utilities.OrbitUtilities.ValidateOrbit(MissionSeed, ref o, FinePrint.Utilities.OrbitType.EQUATORIAL, .1, 0);
            //Log.Info("MCE Orbit Values for satellite Contracts: " + " APA " + o.ApA + " PEA " + o.PeA + " Seed Number " + MissionSeed.ToString());

            if (SaveInfo.SatelliteTypeChoice == 0)  // Using the switch to check which type of contract to load (Random) Repeated for all Satellite types.
            {

                SatTypeName = "Communication";               

                int randomPolar;
                randomPolar = Tools.RandomNumber(1, 100);
                if (randomPolar > 75)
                {
                    //Have To Rebuild Orbit for Polar.. Still pretty simple no real inclination changes yet because of ground stations.
                    o = FinePrint.Utilities.OrbitUtilities.GenerateOrbit(MissionSeed, targetBody, FinePrint.Utilities.OrbitType.POLAR, .4, 1, 1);
                    FinePrint.Utilities.OrbitUtilities.ValidateOrbit(MissionSeed, ref o, FinePrint.Utilities.OrbitType.POLAR, .1, 0);

                    stationNumber = Tools.RandomNumber(5, 7);
                    SetTrackStationNumber(stationNumber);
                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.POLAR,o.inclination,o.eccentricity,o.semiMajorAxis,o.LAN,o.argumentOfPeriapsis,o.meanAnomalyAtEpoch,o.epoch, targetBody, 3), null);
                    if (targetBody == Planetarium.fetch.Home)  // Ground stations only exist on Kerbin.
                    {
                        this.AddParameter(new GroundStationPostion(StationName, trackStationNumber, PolarStationNumber, frequency, true), null);
                    }
                    base.prestige = ContractPrestige.Exceptional;
                }
                else
                {
                    //This is default Orbit that is Equatorial in nature. Uses default orbit and does not have to be rebuilt.  Repeats this pattern for all Satellite Types
                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.EQUATORIAL, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 4), null);
                    if (targetBody == Planetarium.fetch.Home)
                    {
                        this.AddParameter(new GroundStationPostion(StationName, trackStationNumber, PolarStationNumber, frequency, false), null);
                    }
                }
                this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency, moduletype, targetBody), null);     //The satellite core check make sure all match.           
            }
            else if (SaveInfo.SatelliteTypeChoice == 1)
            {
                SatTypeName = "Weather";
                
                int randomPolar;
                randomPolar = Tools.RandomNumber(1, 100);
                if (randomPolar > 70)
                {
                    o = FinePrint.Utilities.OrbitUtilities.GenerateOrbit(MissionSeed, targetBody, FinePrint.Utilities.OrbitType.POLAR, .2, 1, 1);
                    FinePrint.Utilities.OrbitUtilities.ValidateOrbit(MissionSeed, ref o, FinePrint.Utilities.OrbitType.POLAR, .1, 0);

                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.POLAR, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 3), null);
                    this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency, moduletype, targetBody), null);
                }
                else
                {
                    o = FinePrint.Utilities.OrbitUtilities.GenerateOrbit(MissionSeed, targetBody, FinePrint.Utilities.OrbitType.POLAR, .2, 1, 1);
                    FinePrint.Utilities.OrbitUtilities.ValidateOrbit(MissionSeed, ref o, FinePrint.Utilities.OrbitType.POLAR, .1, 0);
                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.RANDOM, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 4), null);
                    this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency, moduletype, targetBody), null);
                }
            }

            else if (SaveInfo.SatelliteTypeChoice == 2)
            {
                SatTypeName = "Navigation";
               
                int randomPolar;
                randomPolar = Tools.RandomNumber(1, 100);
                if (randomPolar > 75)
                {
                    o = FinePrint.Utilities.OrbitUtilities.GenerateOrbit(MissionSeed, targetBody, FinePrint.Utilities.OrbitType.POLAR, .1, 0, 0);
                    FinePrint.Utilities.OrbitUtilities.ValidateOrbit(MissionSeed, ref o, FinePrint.Utilities.OrbitType.POLAR, .1, 0);
                    stationNumber = Tools.RandomNumber(5, 7);
                    SetTrackStationNumber(stationNumber);
                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.POLAR, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 3), null);
                    if (targetBody == Planetarium.fetch.Home)
                    {
                        this.AddParameter(new GroundStationPostion(StationName, trackStationNumber, PolarStationNumber, frequency, true), null);
                    }
                    base.prestige = ContractPrestige.Exceptional;
                }
                else
                {
                    
                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.EQUATORIAL, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 4), null);
                    if (targetBody == Planetarium.fetch.Home)
                    {
                        this.AddParameter(new GroundStationPostion(StationName, trackStationNumber, PolarStationNumber, frequency, false), null);
                    }
                }
                this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency, moduletype, targetBody), null);
                
            }

            else if (SaveInfo.SatelliteTypeChoice == 3)
            {
                SatTypeName = "Research";

                int randomPolar;
                int randomResearchPlanet;
                randomPolar = Tools.RandomNumber(1, 100);
                randomResearchPlanet = Tools.RandomNumber(1, 100);
                if (randomPolar > 90)
                {
                    o = FinePrint.Utilities.OrbitUtilities.GenerateOrbit(MissionSeed, targetBody, FinePrint.Utilities.OrbitType.POLAR, .1, 2, 2);
                    FinePrint.Utilities.OrbitUtilities.ValidateOrbit(MissionSeed, ref o, FinePrint.Utilities.OrbitType.POLAR, .1, 0);
                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.POLAR, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 3), null);
                }
                else
                {
                    o = FinePrint.Utilities.OrbitUtilities.GenerateOrbit(MissionSeed, targetBody, FinePrint.Utilities.OrbitType.RANDOM, .1, 2, 2);
                    FinePrint.Utilities.OrbitUtilities.ValidateOrbit(MissionSeed, ref o, FinePrint.Utilities.OrbitType.POLAR, .1, 0);
                    this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.RANDOM, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 4), null);
                }
                this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency, moduletype, targetBody), null);
            }
            else if (SaveInfo.SatelliteTypeChoice == 4 && targetBody == Planetarium.fetch.Home)
            {
               
                SatTypeName = "Communication";              
                this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.EQUATORIAL, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 4), null);
                if (frequency >= 50)
                {
                    frequency = -10;
                }
                ContractParameter Network1 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency, moduletype, targetBody), null);
                Network1.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("Kerbal Space Center", -74, 0, frequency, false), null);
                ContractParameter Network2 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 1, moduletype, targetBody), null);
                Network2.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("East Shore Station", 16, 0, frequency + 1, false), null);
                ContractParameter Network3 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 2, moduletype, targetBody), null);
                Network3.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("Heart Station", 106, 0, frequency + 2, false), null);
                ContractParameter Network4 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 3, moduletype, targetBody), null);
                Network4.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("Crater Station", -164, 0, frequency + 3, false), null);
                ContractParameter Network5 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 4, moduletype, targetBody), null);
                Network5.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("North Pole Station", 0, 89, frequency + 4, true), null);
                ContractParameter Network6 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 5, moduletype, targetBody), null);
                Network6.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("South Pole Station", 0, -89, frequency + 5, true), null);
            }
            else if (SaveInfo.SatelliteTypeChoice == 5 && targetBody == Planetarium.fetch.Home)
            {
              
                SatTypeName = "Navigation";
                this.AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(FinePrint.Utilities.OrbitType.EQUATORIAL, o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, targetBody, 4), null);
                if (frequency >= 50)
                {
                    frequency = -10;
                }
                ContractParameter Network1 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency, moduletype, targetBody), null);
                Network1.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("Kerbal Space Center", -74, 0, frequency, false), null);
                ContractParameter Network2 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 1, moduletype, targetBody), null);
                Network2.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("East Shore Station", 16, 0, frequency + 1, false), null);
                ContractParameter Network3 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 2, moduletype, targetBody), null);
                Network3.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("Heart Station", 106, 0, frequency + 2, false), null);
                ContractParameter Network4 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 3, moduletype, targetBody), null);
                Network4.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("Crater Station", -164, 0, frequency + 3,false), null);
                ContractParameter Network5 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 4, moduletype, targetBody), null);
                Network5.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("North Pole Station", 0, 89, frequency + 4, true), null);
                ContractParameter Network6 = this.AddParameter(new satelliteCoreCheck(SatTypeName, frequency + 5, moduletype, targetBody), null);
                Network6.SetFunds(18000, 18000 * HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult, targetBody);
                this.AddParameter(new GroundStationPostion("South Pole Station", 0, -89, frequency + 5,true), null);
            }

            else
            {
                Debug.LogWarning("Failed to load satellite contracts on Generation");
                return false;
            }            
            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            bool isComOrNavMission = SaveInfo.SatelliteTypeChoice == 0 || SaveInfo.SatelliteTypeChoice == 2 || SaveInfo.SatelliteTypeChoice == 4 || SaveInfo.SatelliteTypeChoice == 5;
            bool repairEnabled = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().RepairContracts;
            if (parttechUnlock && repairEnabled && isComOrNavMission)
            {
                ContractParameter repairGoal = this.AddParameter(new PartGoal(partName, "Small Repair Panel", partAmount, true, true), null);
                repairGoal.Optional = true;
                repairGoal.SetFunds(8000f * payMult, targetBody);
            }           
            if (HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().VesselMustSurvive == true)
            {
                this.OnDestroy = this.AddParameter(new VesselMustSurvive(), null);
                this.OnDestroy.DisableOnStateChange = false;
            }

            base.SetExpiry(3f, 10f);
            base.SetDeadlineYears(3f, targetBody);

            // Simple Height check for Contract Payouts.
            if (o.ApA < minSMA + 500000)
            {
                base.SetFunds(2000 * payMult, 22000 * payMult, 22000 * payMult, targetBody);
                Log.Info("Satellite Contract Base Pay Less than Type 1of4");
            }
            else if (o.ApA < minSMA + 800000)
            {
                base.SetFunds(4000 * payMult, 38000 * payMult, 38000 * payMult, targetBody);
                Log.Info("Satellite Contract Base Pay Less than Type 2of4");
            }
            else if (o.ApA < minSMA + 2000000)
            {
                base.SetFunds(6500 * payMult, 52000 * payMult, 52000 * payMult, targetBody);
                Log.Info("Satellite Contract Base Pay Less than Type 3of4");
            }
            else
            {
                base.SetFunds(8500 * payMult, 65000 * payMult, 65000 * payMult, targetBody);
                Log.Info("Satellite Contract Base Pay Less than Type 4of4");
            }

            base.SetReputation(8, 18, targetBody);
            this.agent = Tools.GetMalkuthAgent() ?? this.agent;
            return true;
        }
#endregion
#region ContractOverrides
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
            return contractNotes;
        }

        protected override string GetHashString()
        {
            return targetBody.bodyName + Localizer.Format("#autoLOC_MissionController2_1000143") + " " + Localizer.Format("#autoLOC_MissionController2_1000144") + TotalFinished + this.MissionSeed.ToString();		// #autoLOC_MissionController2_1000143 =  For specified Orbit 		// #autoLOC_MissionController2_1000144 =  - Total Done: 
        }
        protected override string GetTitle()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000145") + " " + satType + " " + Localizer.Format("#autoLOC_MissionController2_1000146") + " " + targetBody.bodyName;		// #autoLOC_MissionController2_1000145 = Launch new 		// #autoLOC_MissionController2_1000146 =  Satellite 
        }
        protected override string GetDescription()
        {
            return satStoryDef;
        }
        protected override string GetSynopsys()
        {
            return contractSynops;
        }
        protected override string MessageCompleted()
        {
            SaveInfo.SatelliteContractType = "None";
            SaveInfo.SatelliteContractModule = 0;
            SaveInfo.SatelliteContractFrequency = -1;
            //Log.Info("values for satellites have been reset");
            string summary = Localizer.Format("#autoLOC_MissionController2_1000147") + " " + satType + " " + Localizer.Format("#autoLOC_MissionController2_1000148") + " " + targetBody.bodyName + ".";		// #autoLOC_MissionController2_1000147 = You have successfully delivered our 		// #autoLOC_MissionController2_1000148 =  satellite to orbit around 

            if (frequency > 0f)
            {
                bool isNetwork = satType != null && satType.StartsWith("Network", StringComparison.OrdinalIgnoreCase);
                string freqText = isNetwork
                    ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0}-{1:0.0}", frequency, frequency + 5f)
                    : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0}", frequency);
                summary += string.Format(System.Globalization.CultureInfo.InvariantCulture, "\n\nPayload: {0} | Frequency: {1}", SatTypeName, freqText);
            }

            if (this.GetParameter<GroundStationPostion>() != null && !string.IsNullOrEmpty(StationName) && StationName != "None")
            {
                summary += "\nGround Station: " + StationName;
            }

            return summary;
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");           
            Tools.ContractLoadCheck(node, ref partAmount, 1, partAmount, "pCount");            
            Tools.ContractLoadCheck(node, ref partName, "Default", partName, "pName");
            Tools.ContractLoadCheck(node, ref crewCount, 1, crewCount, "crewcount");      
            Tools.ContractLoadCheck(node, ref scipartamount, 1, scipartamount, "sciamount");           
            Tools.ContractLoadCheck(node, ref TOSName, "Default", TOSName, "tosname");                     
            Tools.ContractLoadCheck(node, ref moduletype, 30, moduletype, "moduletype");
            Tools.ContractLoadCheck(node, ref frequency, 1, frequency, "frequency");           
            Tools.ContractLoadCheck(node, ref satType, "Communication", satType, "sattype");
            Tools.ContractLoadCheck(node, ref satStoryDef, "None Loaded", satStoryDef, "satstory");
            Tools.ContractLoadCheck(node, ref contractNotes, "No load", contractNotes, "satnote");
            Tools.ContractLoadCheck(node, ref satTitlestring, "No Title Loaded", satTitlestring, "sattitle");
            Tools.ContractLoadCheck(node, ref contractSynops, "No Synopsys Loaded", contractSynops, "satsynop");
            Tools.ContractLoadCheck(node, ref SatTypeName, "CommunicationsCore", SatTypeName, "sattypename");
            Tools.ContractLoadCheck(node, ref trackStationNumber, 106, trackStationNumber, "tracknumber");
            Tools.ContractLoadCheck(node, ref PolarStationNumber, 0, PolarStationNumber, "polarstation");
            Tools.ContractLoadCheck(node, ref StationName, "Did Not Load", StationName, "stationname");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);           
            int pcount = partAmount;
            node.AddValue("pCount", partAmount);
            string pname = partName;
            node.AddValue("pName", partName);
            node.AddValue("crewcount", crewCount);
            node.AddValue("sattypename", SatTypeName);
            node.AddValue("sciamount", scipartamount);
            node.AddValue("tosname", TOSName);           
            node.AddValue("moduletype", moduletype);
            node.AddValue("frequency", frequency);            
            node.AddValue("sattype", satType);
            node.AddValue("satstory", satStoryDef);
            node.AddValue("satnote", contractNotes);
            node.AddValue("sattitle", satTitlestring);
            node.AddValue("satsynop", contractSynops);
            node.AddValue("tracknumber", trackStationNumber);
            node.AddValue("polarstation", PolarStationNumber);
            node.AddValue("stationname", StationName);
        }

        //for testing purposes
        public override bool MeetRequirements()
        {
            bool techUnlock = ResearchAndDevelopment.GetTechnologyState("basicScience") == RDTech.State.Available;
            bool techUnlock2 = ResearchAndDevelopment.GetTechnologyState("electrics") == RDTech.State.Available;
            if (techUnlock && techUnlock2)
                return true;
            else
                return false;
        }
        protected static CelestialBody GetUnreachedTargets()
        {
            var bodies = Contract.GetBodies_Reached(true, false);
            if (bodies != null)
            {
                if (bodies.Count > 0)
                    return bodies[UnityEngine.Random.Range(0, bodies.Count)];
            }
            else
            {
                return null;
            }
            return null;
        }
#endregion

    }

    public class EarlyContracts : Contract
    {
        public int crew = 1;
        CelestialBody targetBody; 
        public string BiomeName;
        public int BiomeNumber = 0;
        public float PaymentMultipllier = 1f;
        public int totalContracts;
        public int TotalFinished;
        
        protected override bool Generate()
        {
            if (prestige == ContractPrestige.Trivial)
            {
                return false;
            }
            totalContracts = ContractSystem.Instance.GetCurrentContracts<EarlyContracts>().Count();
            TotalFinished = ContractSystem.Instance.GetCompletedContracts<EarlyContracts>().Count();

            if (totalContracts >= 1)
            {
                return false;
            }
            if (!HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>().EarlyMCEContracts)
            {
                return false;
            }
            if (HighLogic.LoadedSceneIsFlight) { return false; }
            BiomeNumber = Tools.RandomNumber(0, 9);
            switch (BiomeNumber)
            {
                case 0:
                    BiomeName = "Grasslands";
                    PaymentMultipllier = 1f;
                    break;
                case 1:
                    BiomeName = "Highlands";
                    PaymentMultipllier = 1.1f;
                    break;
                case 2:
                    BiomeName = "Mountains";
                    PaymentMultipllier = 1.1f;
                    break;
                case 3:
                    BiomeName = "Deserts";
                    PaymentMultipllier = 1.3f;
                    break;
                case 4:
                    BiomeName = "Badlands";
                    PaymentMultipllier = 1.4f;
                    break;
                case 5:
                    BiomeName = "Tundra";
                    PaymentMultipllier = 1.4f;
                    break;
                case 6:
                    BiomeName = "Ice Caps";
                    PaymentMultipllier = 1.8f;
                    break;
                case 7:
                    BiomeName = "Water";
                    PaymentMultipllier = .6f;
                    break;
                case 8:
                    BiomeName = "Shores";
                    PaymentMultipllier = .2f;
                    break;
                default:
                    BiomeName = "Shores";
                    PaymentMultipllier = .2f;
                    break;
            }
            targetBody = Planetarium.fetch.Home;

            this.AddParameter(new BiomLandingParameters(Planetarium.fetch.Home, true, BiomeName), null);
            this.AddParameter(new CollectScience(targetBody, BodyLocation.Surface), null);

            this.AddParameter(new GetCrewCount(crew), null);

            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            base.SetFunds(4000f * PaymentMultipllier * payMult, 22000f * PaymentMultipllier * payMult, targetBody);
            base.SetExpiry(3f, 10f);
            base.SetDeadlineDays(100f, targetBody);
            base.SetReputation(4f * PaymentMultipllier, targetBody);
            base.SetScience(1f * PaymentMultipllier, targetBody);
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
            return Localizer.Format("#autoLOC_MissionController2_1000149") + " " + targetBody + this.MissionSeed.ToString();		// #autoLOC_MissionController2_1000149 = Launch and land on Biomes of 
        }
        protected override string GetTitle()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000150") + " " + targetBody.bodyName + Localizer.Format("#autoLOC_MissionController2_1000151");		// #autoLOC_MissionController2_1000150 = Land on specific Biome on 		// #autoLOC_MissionController2_1000151 = , Then collect science
        }
        protected override string GetDescription()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000152") + " " + targetBody.bodyName + Localizer.Format("#autoLOC_MissionController2_1000153") + " " + BiomeName + Localizer.Format("#autoLOC_MissionController2_1000154") + " " + crew + " " + Localizer.Format("#autoLOC_MissionController2_1000155");		// #autoLOC_MissionController2_1000152 = Land a vessel on 		// #autoLOC_MissionController2_1000153 =  in the biome called 		// #autoLOC_MissionController2_1000154 = . Then collect science to complete the contract. You must have at least 		// #autoLOC_MissionController2_1000155 =  crew member on your vessel
        }
        protected override string GetSynopsys()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000156") + " " + targetBody.bodyName + ". " + BiomeName + " " + Localizer.Format("#autoLOC_MissionController2_1000157");		// #autoLOC_MissionController2_1000156 = Land at specific Body and Biome we Request 		// #autoLOC_MissionController2_1000157 =  Then collect science.
        }
        protected override string MessageCompleted()
        {          
            return Localizer.Format("#autoLOC_MissionController2_1000158");		// #autoLOC_MissionController2_1000158 = Great job landing at the biome we specified.  The science we have gathered will help us in the future to bring kerbals deeper into our solar system!
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref crew, 1, crew, "crewcount");
            Tools.ContractLoadCheck(node, ref BiomeName, "Test", BiomeName, "biomename");
            Tools.ContractLoadCheck(node, ref PaymentMultipllier, 1.0f, PaymentMultipllier, "paymentmult");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("crewcount", crew);
            node.AddValue("biomename", BiomeName);
            node.AddValue("paymentmult", PaymentMultipllier);
        }

        public override bool MeetRequirements()
        {
            bool techUnlock = ResearchAndDevelopment.GetTechnologyState("heavyRocketry") == RDTech.State.Available;
            bool techUnlock2 = ResearchAndDevelopment.GetTechnologyState("basicScience") == RDTech.State.Available;
            bool techUnlock3 = ResearchAndDevelopment.GetTechnologyState("basicRocketry") == RDTech.State.Available;
            if (techUnlock && techUnlock2)
            {
                return false;
            }
            else if (techUnlock3)
            {
                return true;
            }
            else
                return false;
        }
    }
}
