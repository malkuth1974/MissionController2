using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Contracts;
using Contracts.Parameters;
using FinePrint.Contracts.Parameters;
using KSP.Localization;
using MissionControllerEC.MCEParameters;
using UnityEngine;

namespace MissionControllerEC.MCEContracts
{
    // MC3-REVIEW: Unified mix-and-match Modular Custom Mission contract reusing existing MC3/stock parameters as top-level siblings.
    public class CustomModularMission : CustomContractBase
    {
        private CelestialBody targetBody;
        private string contractTitle = "Modular Mission";
        private string contractDesc = "Complete the selected custom mission objectives.";

        private SaveInfo.ModularMissionMode missionMode = SaveInfo.ModularMissionMode.Orbit;
        private double altMeters = 120000.0;
        private double incDeg = 0.0;

        private bool useOrbitHold = true;
        private double orbitHoldSeconds = 21600.0;

        private bool useSatSpec = false;
        private string satType = "Communication";
        private float satFreq = 100.0f;

        private SaveInfo.ModularScienceType scienceType = SaveInfo.ModularScienceType.None;
        private double scienceSeconds = 3600.0;

        private SaveInfo.ModularCrewMode crewMode = SaveInfo.ModularCrewMode.Any;
        private int crewCount = 1;
        private bool useTourists = false;
        private int touristCount = 1;

        private bool repairBonus = false;
        private bool plantFlag = false;
        private bool returnHome = false;
        private bool useDocking = false;
        private bool dockTwoLaunch = false;
        private string dockVesselId = string.Empty;
        private string dockVesselName = "None Loaded";
        private bool useEvaAttach = false;
        private uint evaVesselPersistentId = 0;
        private string evaVesselName = "None Loaded";
        private string evaPartName = "solarPanels5";
        private bool usePhase = false;
        private uint phaseAnchorPersistentId = 0;
        private string phaseAnchorName = "Anchor Satellite";
        private double phaseDeg = 180.0;
        private bool tightOrbit = false;
        private bool rushDeadline = false;
        private bool overCapacityBonus = false;
        private bool overCapacityAwarded = false;
        private bool hasReachedOrbit = false;
        private int awardedExtraSeats = 0;
        private double awardedBonusFunds = 0;
        private float awardedBonusRep = 0f;
        private readonly List<string> activeExtensionModuleIds = new List<string>();
        private readonly Dictionary<string, ConfigNode> extensionModuleStates = new Dictionary<string, ConfigNode>(StringComparer.Ordinal);

        // Read-only accessors used by MCETargetMarkerRenderer to highlight active docking/EVA targets.
        internal string DockVesselId => dockVesselId;
        internal string DockVesselName => dockVesselName;
        internal bool UseEvaAttach => useEvaAttach;
        internal uint EvaVesselPersistentId => evaVesselPersistentId;
        internal string EvaVesselName => evaVesselName;

        // MC3-REVIEW: Unlock ModularMission at 'start'; individual objectives (Repair Panel, scanners) still respect their own tech gates.
        protected override string RequiredTechNode => "start";

        protected override bool LegacyPendingFlag
        {
            get => SaveInfo.ModularMissionOn;
            set => SaveInfo.ModularMissionOn = value;
        }

        protected override string NotificationTitle => contractTitle;

        protected override bool GenerateCustom()
        {
            SaveInfo.EnsureModularMissionDefaults();
            if (!SaveInfo.ModularMissionValid)
            {
                Debug.LogWarning(string.Format(
                    "[MCE Modular] GenerateCustom aborted: ModularMissionValid=false (bodyIdx={0}, mode={1}, objCount={2}, science={3}).",
                    SaveInfo.ModularMissionBodyIDX, SaveInfo.ModularMode, SaveInfo.GetModularObjectiveCount(), SaveInfo.ModularScience));
                return false;
            }

            targetBody = Tools.GetSafeBody(SaveInfo.ModularMissionBodyIDX);
            if (targetBody == null)
            {
                Debug.LogWarning("[MCE Modular] GenerateCustom aborted: targetBody is null for idx " + SaveInfo.ModularMissionBodyIDX);
                return false;
            }

            contractTitle = SaveInfo.ModularMissionName;
            contractDesc = SaveInfo.ModularMissionDesc;
            missionMode = SaveInfo.ModularMode;
            altMeters = SaveInfo.ModularAltMeters;
            incDeg = SaveInfo.ModularIncDeg;
            useOrbitHold = SaveInfo.ModularUseOrbitHold;
            orbitHoldSeconds = SaveInfo.ModularOrbitHoldSeconds;
            useSatSpec = SaveInfo.ModularUseSatSpec;
            satType = SaveInfo.ModularSatType;
            satFreq = SaveInfo.ModularSatFreq;
            scienceType = SaveInfo.ModularScience;
            scienceSeconds = SaveInfo.ModularScienceSeconds;
            crewMode = SaveInfo.ModularCrew;
            crewCount = SaveInfo.ModularCrewCount;
            useTourists = SaveInfo.ModularUseTourists;
            touristCount = SaveInfo.ModularTouristCount;
            if (crewMode == SaveInfo.ModularCrewMode.Tourists)
            {
                crewMode = SaveInfo.ModularCrewMode.Any;
                useTourists = true;
                touristCount = crewCount;
            }
            repairBonus = SaveInfo.ModularRepairBonus;
            plantFlag = SaveInfo.ModularPlantFlag;
            returnHome = SaveInfo.ModularReturnHome;
            useDocking = SaveInfo.ModularUseDocking;
            dockTwoLaunch = SaveInfo.ModularDockTwoLaunch;
            dockVesselId = SaveInfo.ModularDockVesselId ?? string.Empty;
            dockVesselName = SaveInfo.ModularDockVesselName ?? "Target Vessel";
            useEvaAttach = SaveInfo.ModularUseEvaAttach;
            evaVesselPersistentId = SaveInfo.ModularEvaVesselPersistentId;
            evaVesselName = SaveInfo.ModularEvaVesselName ?? "Target Satellite";
            evaPartName = string.IsNullOrEmpty(SaveInfo.ModularEvaPartName) ? "solarPanels5" : SaveInfo.ModularEvaPartName;
            usePhase = SaveInfo.ModularUsePhase;
            phaseAnchorPersistentId = SaveInfo.ModularPhaseAnchorPersistentId;
            phaseAnchorName = SaveInfo.ModularPhaseAnchorName ?? "Anchor Satellite";
            phaseDeg = SaveInfo.ModularPhaseDeg;
            tightOrbit = SaveInfo.ModularTightOrbit;
            rushDeadline = SaveInfo.ModularRushDeadline;
            overCapacityBonus = SaveInfo.ModularOverCapacityBonus;

            float payMult = GetPayoutMultiplier();
            CelestialBody homeBody = Planetarium.fetch != null ? Planetarium.fetch.Home : null;

            // 1. Primary Destination / Mode Parameter(s)
            if (missionMode == SaveInfo.ModularMissionMode.Flyby)
            {
                double minFlyby = (targetBody.atmosphere ? targetBody.atmosphereDepth : 20000.0) + 5000.0;
                double maxFlyby = Math.Max(minFlyby + 50000.0, altMeters);
                ContractParameter flybyGoal = AddParameter(new FlyByCelestialBodyGoal(targetBody, maxFlyby, minFlyby), null);
                flybyGoal.DisableOnStateChange = true;
                flybyGoal.SetFunds(2500f * payMult, targetBody);
                flybyGoal.SetReputation(2f, targetBody);
            }
            else if (missionMode == SaveInfo.ModularMissionMode.Orbit)
            {
                // Bug Fix & Lesson:
                // 1) Stock SpecificOrbitParameter is what draws the glowing Map View orbit ring (and feeds TimeCountdownOrbits).
                //    Custom SatPeAOrbitGoal/SatApAOrbitGoal/Inclination do NOT draw a Map View ring.
                // 2) When useEvaAttach is active, intercepting/phasing to the target vessel throws off ApA/PeA/Inc, so we use
                //    InOrbitGoal (locked on completion) instead of SpecificOrbitParameter; ConstructionParameter enforces rendezvous.
                if (useEvaAttach)
                {
                    ContractParameter orbitGoal = AddParameter(new InOrbitGoal(targetBody), null);
                    orbitGoal.DisableOnStateChange = true;
                    orbitGoal.SetFunds(3500f * payMult, targetBody);
                    orbitGoal.SetReputation(2f, targetBody);
                }
                else
                {
                    double semiMajorAxis = targetBody.Radius + Math.Max(1000.0, altMeters);
                    double ecc = 0.0;
                    double inc = incDeg;
                    double lan = Math.Abs(inc) > 1.0 ? Math.Abs(MissionSeed % 360) : 0.0;
                    double argPe = 0.0;

                    // When Constellation Phasing is active, lock SpecificOrbitParameter to the anchor's
                    // exact orbital plane (SMA, eccentricity, un-clamped inclination, LAN, argPe).
                    if (usePhase && phaseAnchorPersistentId != 0)
                    {
                        Vessel anchor = PhaseAngleParameter.FindVesselByPersistentId(phaseAnchorPersistentId);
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
                    double deviationWindow = tightOrbit ? 3.0 : (useSatSpec || usePhase ? 5.0 : 10.0);
                    ContractParameter specOrbit = AddParameter(new FinePrint.Contracts.Parameters.SpecificOrbitParameter(
                        orbitType, inc, ecc, semiMajorAxis, lan, argPe, 0.0, 0.0, targetBody, deviationWindow), null);
                    // Bug fix — Lesson learned: Never set DisableOnStateChange = true on SpecificOrbitParameter while Incomplete;
                    // ContractParameter.SetIncomplete() also checks DisableOnStateChange and will permanently disable the parameter
                    // before it can ever complete. Lock and disable it only after it transitions to Complete.
                    specOrbit.DisableOnStateChange = false;
                    specOrbit.SetFunds(3500f * payMult, targetBody);
                    specOrbit.SetReputation(2f, targetBody);
                }
            }
            else
            {
                ContractParameter landTarget = AddParameter(new LandingParameters(targetBody, true), null);
                landTarget.DisableOnStateChange = true;
                landTarget.SetFunds(5000f * payMult, targetBody);
                landTarget.SetReputation(4f, targetBody);

                if (missionMode == SaveInfo.ModularMissionMode.LandingAndReturn && homeBody != null && !targetBody.Equals(homeBody))
                {
                    ContractParameter returnHome = AddParameter(new LandingParameters(homeBody, true, true), null);
                    returnHome.DisableOnStateChange = true;
                    returnHome.SetFunds(4500f * payMult, homeBody);
                    returnHome.SetReputation(3f, homeBody);
                }
            }

            // 2. Toggleable Objectives (kept as top-level siblings so TimeCountdownOrbits.AllChildOff cannot block siblings)
            if (useOrbitHold)
            {
                ContractParameter hold = AddParameter(new TimeCountdownOrbits(targetBody, orbitHoldSeconds, true), null);
                hold.DisableOnStateChange = true;
                hold.SetFunds(4000f * payMult, targetBody);
                hold.SetReputation(3f, targetBody);
            }

            if (useSatSpec)
            {
                ContractParameter satParam = AddParameter(new satelliteCoreCheck(satType, satFreq, 1f, targetBody), null);
                satParam.DisableOnStateChange = true;
                satParam.SetFunds(5500f * payMult, targetBody);
                satParam.SetReputation(3f, targetBody);
            }

            if (scienceType == SaveInfo.ModularScienceType.OrbitalIonization)
            {
                ContractParameter orbSci = AddParameter(new OrbialResearchPartCheck(targetBody, scienceSeconds), null);
                orbSci.SetFunds(5000f * payMult, targetBody);
                orbSci.SetScience(4f, targetBody);
            }
            else if (scienceType == SaveInfo.ModularScienceType.LanderMassSpec)
            {
                ContractParameter landSci = AddParameter(new LanderResearchPartCheck(targetBody, scienceSeconds), null);
                landSci.SetFunds(6500f * payMult, targetBody);
                landSci.SetScience(6f, targetBody);
            }
            else if (scienceType == SaveInfo.ModularScienceType.SurfaceSample)
            {
                ContractParameter sampleSci = AddParameter(new RecoverSurfaceSample(targetBody), null);
                sampleSci.DisableOnStateChange = true;
                sampleSci.SetFunds(6500f * payMult, targetBody);
                sampleSci.SetScience(5f, targetBody);
            }
            else if (scienceType == SaveInfo.ModularScienceType.StockScience)
            {
                BodyLocation loc = (missionMode == SaveInfo.ModularMissionMode.Orbit || missionMode == SaveInfo.ModularMissionMode.Flyby)
                    ? BodyLocation.Space
                    : BodyLocation.Surface;
                ContractParameter stockSci = AddParameter(new CollectScience(targetBody, loc), null);
                stockSci.DisableOnStateChange = true;
                stockSci.SetFunds(4500f * payMult, targetBody);
                stockSci.SetScience(3f, targetBody);
            }

            if (crewMode == SaveInfo.ModularCrewMode.UncrewedProbe)
            {
                AddParameter(new GetCrewCount(0), null);
            }
            else
            {
                // When both Crewed and Tourists are selected, require crewCount + touristCount total seats so
                // tourists alone cannot satisfy the crew requirement.
                if (crewMode == SaveInfo.ModularCrewMode.Crewed)
                {
                    int minTotalCrew = useTourists ? (crewCount + touristCount) : crewCount;
                    AddParameter(new GetCrewCount(minTotalCrew), null);
                }

                if (useTourists)
                {
                    if (SaveInfo.TourisNames.Count == 0)
                        Tools.CivilianName();

                    FlightLog.EntryType destType = missionMode == SaveInfo.ModularMissionMode.Flyby
                        ? FlightLog.EntryType.Flyby
                        : (missionMode == SaveInfo.ModularMissionMode.Orbit
                            ? FlightLog.EntryType.Orbit
                            : FlightLog.EntryType.Land);

                    int added = 0;
                    foreach (string touristName in SaveInfo.TourisNames)
                    {
                        if (added >= touristCount)
                            break;

                        KerbalTourParameter tour = new KerbalTourParameter(touristName, ProtoCrewMember.Gender.Male);
                        AddParameter(tour);
                        tour.AddParameter(new KerbalDestinationParameter(targetBody, destType, touristName));
                        if (homeBody != null && (missionMode == SaveInfo.ModularMissionMode.Orbit || missionMode == SaveInfo.ModularMissionMode.Flyby || !targetBody.Equals(homeBody)))
                            tour.AddParameter(new LandOnBody(homeBody));
                        tour.SetFunds(9500f * payMult, targetBody);
                        added++;
                    }
                }

                if (crewMode == SaveInfo.ModularCrewMode.Crewed || useTourists)
                    AddParameter(new KerbalDeaths(0), null);
            }

            if (plantFlag)
            {
                ContractParameter flagParam = AddParameter(new PlantFlag(targetBody), null);
                flagParam.DisableOnStateChange = true;
                flagParam.SetFunds(5000f * payMult, targetBody);
                flagParam.SetReputation(3f, targetBody);
            }

            // MC3-REVIEW: Return Home must pass requirePriorOffworldLanding: false here.
            // requirePriorOffworldLanding waits for another LandingParameters on a different body,
            // which Flyby/Orbit missions don't have (causing Kerbin landing to stay Incomplete).
            // LaunchTrue + != PRELAUNCH in LandingParameters already prevents launchpad auto-complete.
            if (returnHome && missionMode != SaveInfo.ModularMissionMode.LandingAndReturn && homeBody != null && !targetBody.Equals(homeBody))
            {
                ContractParameter returnParam = AddParameter(new LandingParameters(homeBody, true, false), null);
                returnParam.DisableOnStateChange = true;
                returnParam.SetFunds(5500f * payMult, homeBody);
                returnParam.SetReputation(3f, homeBody);
            }

            if (useDocking)
            {
                if (dockTwoLaunch)
                {
                    ContractParameter dockParam = AddParameter(new TwoLaunchDockingGoal(targetBody), null);
                    dockParam.DisableOnStateChange = true;
                    dockParam.SetFunds(9000f * payMult, targetBody);
                    dockParam.SetReputation(5f, targetBody);
                }
                else if (!string.IsNullOrEmpty(dockVesselId))
                {
                    ContractParameter dockParam = AddParameter(new TargetDockingGoal(dockVesselId, dockVesselName), null);
                    dockParam.DisableOnStateChange = true;
                    dockParam.SetFunds(6500f * payMult, targetBody);
                    dockParam.SetReputation(4f, targetBody);
                }
            }

            // MC3-REVIEW: Stock ConstructionParameter (turns out Squad added real EVA part-attaching in KSP 1.11—only 7 years after MCE's fake point-and-click satellite repairs!).
            // Didn't even know they added this! Cool—now you can use it in custom contracts with no need to spawn a fake vessel, just go to your existing vessel.
            // Args: internal part name, target vessel persistentId, display name, and celestial body.
            if (useEvaAttach && evaVesselPersistentId != 0)
            {
                ContractParameter evaParam = AddParameter(new ConstructionParameter(evaPartName, evaVesselPersistentId, evaVesselName, targetBody), null);
                evaParam.DisableOnStateChange = true;
                evaParam.SetFunds(8000f * payMult, targetBody);
                evaParam.SetReputation(4f, targetBody);
            }

            if (missionMode == SaveInfo.ModularMissionMode.Orbit && usePhase && phaseAnchorPersistentId != 0)
            {
                ContractParameter phaseParam = AddParameter(
                    new PhaseAngleParameter(targetBody, phaseAnchorPersistentId, phaseAnchorName, phaseDeg), null);
                phaseParam.DisableOnStateChange = true;
                phaseParam.SetFunds(6500f * payMult, targetBody);
                phaseParam.SetReputation(4f, targetBody);
            }

            if (repairBonus)
                Tools.TryAddOptionalRepairPanel(this, targetBody);

            // External Add-On Modular Objectives (registered via MC3Api)
            activeExtensionModuleIds.Clear();
            extensionModuleStates.Clear();
            IReadOnlyList<MC3ModularModule> extModules = MC3Api.GetRegisteredModularModules();
            for (int i = 0; i < extModules.Count; i++)
            {
                MC3ModularModule mod = extModules[i];
                if (!MC3Api.SafeIsAvailable(mod, targetBody, missionMode) || !MC3Api.SafeIsEnabled(mod))
                    continue;

                if (mod.CreateParameters != null)
                {
                    try
                    {
                        IEnumerable<ContractParameter> created = mod.CreateParameters(this, targetBody, payMult);
                        if (created != null)
                        {
                            foreach (ContractParameter cp in created)
                            {
                                if (cp != null)
                                    AddParameter(cp, null);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[MCE Modular] Extension CreateParameters error (" + mod.Id + "): " + ex.Message);
                        continue;
                    }
                }

                activeExtensionModuleIds.Add(mod.Id);
                if (mod.SaveState != null)
                {
                    ConfigNode stateNode = new ConfigNode("MC3_EXT_MODULE");
                    stateNode.AddValue("id", mod.Id);
                    try { mod.SaveState(stateNode); }
                    catch (Exception ex) { Debug.LogWarning("[MCE Modular] Extension SaveState error (" + mod.Id + "): " + ex.Message); }
                    extensionModuleStates[mod.Id] = stateNode;
                }
            }

            // 3. Base Rewards & Challenge Modifiers
            ComputeBaseEconomy(
                targetBody, missionMode, useOrbitHold, useSatSpec, scienceType, crewMode, crewCount,
                useTourists, touristCount,
                plantFlag, returnHome, useDocking, dockTwoLaunch, useEvaAttach, usePhase, tightOrbit, rushDeadline, payMult,
                out double adv, out double comp, out double fail, out float sci, out float minRep, out float maxRep);

            SetExpiry(5f, 20f);
            SetDeadlineYears(rushDeadline ? 1.5f : 3.5f, targetBody);
            SetReputation(minRep, maxRep, targetBody);
            SetFunds((float)adv, (float)comp, (float)fail, targetBody);
            if (sci > 0f)
                SetScience(sci, targetBody);

            Debug.Log(string.Format(
                "[MCE Modular] Generated '{0}' | body={1} mode={2} hold={3} sat={4} sci={5} crew={6}({7}) repair={8} tight={9} rush={10} overCap={11} | adv={12:N0} comp={13:N0} params={14}",
                contractTitle, targetBody.bodyName, missionMode, useOrbitHold, useSatSpec, scienceType,
                crewMode, crewCount, repairBonus, tightOrbit, rushDeadline, overCapacityBonus,
                adv, comp, ParameterCount));

            return true;
        }

        internal static void ComputeBaseEconomy(
            CelestialBody body,
            SaveInfo.ModularMissionMode mode,
            bool useHold,
            bool useSat,
            SaveInfo.ModularScienceType sciType,
            SaveInfo.ModularCrewMode crew,
            int crewCnt,
            bool isTourists,
            int touristCnt,
            bool isPlantFlag,
            bool isReturnHome,
            bool isDocking,
            bool isDockTwoLaunch,
            bool isEvaAttach,
            bool isPhase,
            bool isTightOrbit,
            bool isRush,
            float payMult,
            out double advance,
            out double completion,
            out double failure,
            out float science,
            out float minRep,
            out float maxRep)
        {
            double baseComp = mode == SaveInfo.ModularMissionMode.Flyby ? 14000.0
                : (mode == SaveInfo.ModularMissionMode.Orbit ? 22000.0
                    : (mode == SaveInfo.ModularMissionMode.Landing ? 34000.0 : 48000.0));
            float baseSci = 0f;
            float baseRep = mode == SaveInfo.ModularMissionMode.Flyby ? 7f
                : (mode == SaveInfo.ModularMissionMode.Orbit ? 10f : 16f);

            if (useHold) { baseComp += 8000.0; baseRep += 3f; }
            if (useSat) { baseComp += 11000.0; baseRep += 4f; }
            if (isPlantFlag) { baseComp += 6500.0; baseRep += 3f; }
            if (isReturnHome) { baseComp += 9500.0; baseRep += 3f; }
            if (isDocking) { baseComp += isDockTwoLaunch ? 14000.0 : 10500.0; baseRep += isDockTwoLaunch ? 5f : 4f; }
            if (isEvaAttach) { baseComp += 12000.0; baseRep += 4f; }
            if (isPhase) { baseComp += 10000.0; baseRep += 4f; }
            if (sciType == SaveInfo.ModularScienceType.OrbitalIonization) { baseComp += 9000.0; baseSci += 4f; }
            else if (sciType == SaveInfo.ModularScienceType.LanderMassSpec) { baseComp += 13000.0; baseSci += 6f; }
            else if (sciType == SaveInfo.ModularScienceType.SurfaceSample) { baseComp += 15000.0; baseSci += 6f; }
            else if (sciType == SaveInfo.ModularScienceType.StockScience) { baseComp += 7500.0; baseSci += 3f; }

            if (crew == SaveInfo.ModularCrewMode.Crewed) { baseComp += 6000.0 * crewCnt; baseRep += 2f * crewCnt; }
            else if (crew == SaveInfo.ModularCrewMode.UncrewedProbe) { baseComp += 3500.0; }
            if (isTourists) { baseComp += 9000.0 * touristCnt; baseRep += 3f * touristCnt; }

            MC3ModularModuleReward extDelta = MC3Api.ComputeModularRewardDelta(body, mode);
            if (extDelta != null)
            {
                baseComp += extDelta.CompletionFundsDelta;
                baseSci += extDelta.ScienceDelta;
                baseRep += extDelta.ReputationDelta;
            }

            double modMult = 1.0;
            float repMult = 1.0f;
            if (isTightOrbit) { modMult += 0.25; repMult += 0.25f; }
            if (isRush) { modMult += 0.20; repMult += 0.20f; }

            completion = Math.Round(baseComp * modMult * payMult);
            advance = Math.Round(completion * 0.25);
            failure = Math.Round(completion * 0.80);
            science = baseSci;
            minRep = (float)Math.Round(baseRep * repMult, 1);
            maxRep = (float)Math.Round(baseRep * 1.5f * repMult, 1);
        }

        private static readonly MethodInfo ContractParamSetCompleteMethod =
            typeof(ContractParameter).GetMethod("SetComplete", BindingFlags.Instance | BindingFlags.NonPublic);

        private static void ForceRestoreOrbitComplete(ContractParameter cp)
        {
            if (cp == null)
                return;

            cp.DisableOnStateChange = true;
            if (cp.State != ParameterState.Complete && ContractParamSetCompleteMethod != null)
                ContractParamSetCompleteMethod.Invoke(cp, null);
            if (cp.Enabled)
                cp.Disable();
        }

        protected override void OnRegister()
        {
            base.OnRegister();
            LockReachedOrbitParameters();
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();
            if (ContractState != State.Active)
                return;

            LockReachedOrbitParameters();
            if (!hasReachedOrbit)
                return;

            for (int i = 0; i < ParameterCount; i++)
            {
                ContractParameter cp = GetParameter(i);
                if (cp != null && !cp.Optional && cp.State != ParameterState.Complete && !(cp is SpecificOrbitParameter))
                    return;
            }
            Complete();
        }

        private void LockReachedOrbitParameters()
        {
            for (int i = 0; i < ParameterCount; i++)
            {
                ContractParameter cp = GetParameter(i);
                if (!(cp is SpecificOrbitParameter))
                    continue;

                if (cp.State == ParameterState.Complete)
                {
                    hasReachedOrbit = true;
                    ForceRestoreOrbitComplete(cp);
                }
                else if (hasReachedOrbit)
                {
                    // Bug fix — Lesson learned: If docking, vessel switching, or an earlier build reset SpecificOrbitParameter
                    // after orbit was already reached, restore its Complete state and disable it so the checkmark stays green.
                    ForceRestoreOrbitComplete(cp);
                }
                else
                {
                    // Bug fix — Lesson learned: If a prior build set DisableOnStateChange = true while Incomplete,
                    // SetIncomplete() disabled the parameter permanently. Keep it enabled and unlocked until it completes.
                    cp.DisableOnStateChange = false;
                    if (!cp.Enabled)
                        cp.Enable();
                }
            }
        }

        // MC3-REVIEW: Complete as soon as all mandatory parameters are Complete (handles Kerbin recovery when optional bonuses are skipped).
        protected override void OnParameterStateChange(ContractParameter p)
        {
            base.OnParameterStateChange(p);
            if (p is SpecificOrbitParameter)
            {
                if (p.State == ParameterState.Complete)
                {
                    hasReachedOrbit = true;
                    ForceRestoreOrbitComplete(p);
                }
                else if (hasReachedOrbit)
                {
                    ForceRestoreOrbitComplete(p);
                }
            }

            if (ContractState != State.Active)
                return;

            for (int i = 0; i < ParameterCount; i++)
            {
                ContractParameter cp = GetParameter(i);
                if (cp != null && !cp.Optional && cp.State != ParameterState.Complete && !(cp is SpecificOrbitParameter && hasReachedOrbit))
                    return;
            }
            Debug.Log("[MCE Modular] All mandatory parameters Complete for '" + contractTitle + "' -> completing contract.");
            Complete();
        }

        protected override void OnCompleted()
        {
            base.OnCompleted();
            if (!overCapacityBonus || overCapacityAwarded)
                return;

            int requiredSeats = (crewMode == SaveInfo.ModularCrewMode.Crewed ? crewCount : 0)
                + (useTourists ? touristCount : 0);
            if (requiredSeats <= 0)
                requiredSeats = 1;

            Vessel v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            if (v == null)
                return;

            int extraSeats = Math.Max(0, v.GetCrewCapacity() - requiredSeats);
            int cappedExtra = Math.Min(extraSeats, Math.Max(2, requiredSeats * 2));
            if (cappedExtra <= 0)
                return;

            overCapacityAwarded = true;
            awardedExtraSeats = cappedExtra;

            float bodyWeight = (GameVariables.Instance != null && targetBody != null)
                ? Math.Max(1f, GameVariables.Instance.GetContractDestinationWeight(targetBody))
                : 1f;
            awardedBonusFunds = Math.Round(4000.0 * cappedExtra * bodyWeight * GetPayoutMultiplier());
            awardedBonusRep = (float)Math.Round(1.0 * cappedExtra * bodyWeight, 1);

            Debug.Log(string.Format(
                "[MCE Modular] Over-Capacity Bonus awarded on '{0}': +{1} seats (+${2:N0} Funds, +{3:0.#} Rep).",
                contractTitle, cappedExtra, awardedBonusFunds, awardedBonusRep));

            if (HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER)
            {
                if (Funding.Instance != null && awardedBonusFunds > 0)
                    Funding.Instance.AddFunds(awardedBonusFunds, TransactionReasons.ContractReward);
                if (Reputation.Instance != null && awardedBonusRep > 0f)
                    Reputation.Instance.AddReputation(awardedBonusRep, TransactionReasons.ContractReward);
            }

            ScreenMessages.PostScreenMessage(
                string.Format("Modular Over-Capacity Bonus: +{0} extra seats (+${1:N0} Funds, +{2:0.#} Rep)!",
                    cappedExtra, awardedBonusFunds, awardedBonusRep),
                8f,
                ScreenMessageStyle.UPPER_CENTER);
        }

        protected override void OnCustomAccepted()
        {
            Debug.Log("[MCE Modular] Accepted '" + contractTitle + "' (crewMode=" + crewMode + ", count=" + crewCount + ", useTourists=" + useTourists + ", touristCount=" + touristCount + ").");
            if (useTourists && touristCount > 0)
            {
                if (SaveInfo.TourisNames.Count == 0)
                    Tools.CivilianName();
                Tools.SpawnCivilianKerbMCE(touristCount);
            }
        }

        protected override void OnCancelled()
        {
            if (useTourists)
                Tools.CivilianGoHome();
        }

        protected override void OnFailed()
        {
            if (useTourists)
                Tools.CivilianGoHome();
        }

        protected override void OnOfferExpired()
        {
            if (useTourists)
                Tools.CivilianGoHome();
        }

        protected override string GetHashString()
        {
            return "Modular Mission " + (targetBody != null ? targetBody.bodyName : "Target") + " " + MissionSeed;
        }

        protected override string GetTitle() => Tools.AppendBodyIfMissing(contractTitle, targetBody);
        protected override string GetDescription() => contractDesc;

        protected override string GetSynopsys()
        {
            return Localizer.Format("Custom Modular Mission at " + (targetBody != null ? targetBody.bodyName : "target body") + " (" + missionMode + ").");
        }

        protected override string GetNotes()
        {
            return overCapacityBonus
                ? "Over-Capacity Bonus active: extra crew seats beyond mission requirements earn bonus Funds & Rep."
                : "Complete all mandatory mission objectives to earn your contract payout.";
        }

        protected override string GetCustomCompletedMessage()
        {
            if (overCapacityAwarded && awardedExtraSeats > 0)
            {
                return string.Format(
                    "Modular Mission complete! Over-Capacity Bonus awarded for +{0} extra seats: +${1:N0} Funds, +{2:0.#} Rep.",
                    awardedExtraSeats, awardedBonusFunds, awardedBonusRep);
            }
            return "Modular Mission complete! All selected objectives were achieved.";
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref contractTitle, "Modular Mission", contractTitle, "contractTitle");
            Tools.ContractLoadCheck(node, ref contractDesc, "Complete the selected custom mission objectives.", contractDesc, "contractDesc");

            int modeInt = (int)missionMode;
            Tools.ContractLoadCheck(node, ref modeInt, 0, modeInt, "missionMode");
            missionMode = (SaveInfo.ModularMissionMode)Math.Max(0, Math.Min(3, modeInt));

            Tools.ContractLoadCheck(node, ref altMeters, 120000.0, altMeters, "altMeters");
            Tools.ContractLoadCheck(node, ref incDeg, 0.0, incDeg, "incDeg");
            Tools.ContractLoadCheck(node, ref useOrbitHold, true, useOrbitHold, "useOrbitHold");
            Tools.ContractLoadCheck(node, ref orbitHoldSeconds, 21600.0, orbitHoldSeconds, "orbitHoldSeconds");
            Tools.ContractLoadCheck(node, ref useSatSpec, false, useSatSpec, "useSatSpec");
            Tools.ContractLoadCheck(node, ref satType, "Communication", satType, "satType");
            Tools.ContractLoadCheck(node, ref satFreq, 100.0f, satFreq, "satFreq");

            int sciInt = (int)scienceType;
            Tools.ContractLoadCheck(node, ref sciInt, 0, sciInt, "scienceType");
            scienceType = (SaveInfo.ModularScienceType)Math.Max(0, Math.Min(4, sciInt));
            Tools.ContractLoadCheck(node, ref scienceSeconds, 3600.0, scienceSeconds, "scienceSeconds");

            int crewInt = (int)crewMode;
            Tools.ContractLoadCheck(node, ref crewInt, 0, crewInt, "crewMode");
            crewMode = (SaveInfo.ModularCrewMode)Math.Max(0, Math.Min(3, crewInt));
            Tools.ContractLoadCheck(node, ref crewCount, 1, crewCount, "crewCount");
            Tools.ContractLoadCheck(node, ref useTourists, false, useTourists, "useTourists");
            Tools.ContractLoadCheck(node, ref touristCount, 1, touristCount, "touristCount");
            if (crewMode == SaveInfo.ModularCrewMode.Tourists)
            {
                crewMode = SaveInfo.ModularCrewMode.Any;
                useTourists = true;
                touristCount = crewCount;
            }

            Tools.ContractLoadCheck(node, ref repairBonus, false, repairBonus, "repairBonus");
            Tools.ContractLoadCheck(node, ref plantFlag, false, plantFlag, "plantFlag");
            Tools.ContractLoadCheck(node, ref returnHome, false, returnHome, "returnHome");
            Tools.ContractLoadCheck(node, ref useDocking, false, useDocking, "useDocking");
            Tools.ContractLoadCheck(node, ref dockTwoLaunch, false, dockTwoLaunch, "dockTwoLaunch");
            Tools.ContractLoadCheck(node, ref dockVesselId, string.Empty, dockVesselId, "dockVesselId");
            Tools.ContractLoadCheck(node, ref dockVesselName, "Target Vessel", dockVesselName, "dockVesselName");
            Tools.ContractLoadCheck(node, ref useEvaAttach, false, useEvaAttach, "useEvaAttach");
            string evaIdStr = node.GetValue("evaVesselPersistentId");
            if (!uint.TryParse(evaIdStr, out evaVesselPersistentId))
                evaVesselPersistentId = 0;
            Tools.ContractLoadCheck(node, ref evaVesselName, "Target Satellite", evaVesselName, "evaVesselName");
            Tools.ContractLoadCheck(node, ref evaPartName, "solarPanels5", evaPartName, "evaPartName");
            Tools.ContractLoadCheck(node, ref usePhase, false, usePhase, "usePhase");
            if (!uint.TryParse(node.GetValue("phaseAnchorPersistentId"), out phaseAnchorPersistentId))
                phaseAnchorPersistentId = 0;
            Tools.ContractLoadCheck(node, ref phaseAnchorName, "Anchor Satellite", phaseAnchorName, "phaseAnchorName");
            Tools.ContractLoadCheck(node, ref phaseDeg, 180.0, phaseDeg, "phaseDeg");
            Tools.ContractLoadCheck(node, ref tightOrbit, false, tightOrbit, "tightOrbit");
            Tools.ContractLoadCheck(node, ref rushDeadline, false, rushDeadline, "rushDeadline");
            Tools.ContractLoadCheck(node, ref overCapacityBonus, false, overCapacityBonus, "overCapacityBonus");
            Tools.ContractLoadCheck(node, ref overCapacityAwarded, false, overCapacityAwarded, "overCapacityAwarded");
            Tools.ContractLoadCheck(node, ref hasReachedOrbit, false, hasReachedOrbit, "hasReachedOrbit");
            // Bug fix — Lesson learned: Contract.OnLoad runs for Finished/Cancelled/Offered contracts as well;
            // only lock or re-enable SpecificOrbitParameter on Active contracts to prevent double-register or mid-load completion.
            if (ContractState == State.Active)
                LockReachedOrbitParameters();

            activeExtensionModuleIds.Clear();
            extensionModuleStates.Clear();
            ConfigNode[] extNodes = node.GetNodes("MC3_EXT_MODULE");
            if (extNodes != null && extNodes.Length > 0)
            {
                IReadOnlyList<MC3ModularModule> registered = MC3Api.GetRegisteredModularModules();
                for (int i = 0; i < extNodes.Length; i++)
                {
                    ConfigNode extNode = extNodes[i];
                    string extId = extNode.GetValue("id");
                    if (string.IsNullOrEmpty(extId))
                        continue;

                    activeExtensionModuleIds.Add(extId);
                    extensionModuleStates[extId] = extNode;

                    for (int m = 0; m < registered.Count; m++)
                    {
                        MC3ModularModule mod = registered[m];
                        if (mod != null && string.Equals(mod.Id, extId, StringComparison.OrdinalIgnoreCase) && mod.LoadState != null)
                        {
                            try { mod.LoadState(extNode); }
                            catch (Exception ex) { Debug.LogWarning("[MCE Modular] Extension LoadState error (" + extId + "): " + ex.Message); }
                        }
                    }
                }
            }

            Debug.Log(string.Format(
                "[MCE Modular] OnLoad '{0}' | body={1} mode={2} hold={3} sat={4} sci={5} crew={6}({7})",
                contractTitle, targetBody != null ? targetBody.bodyName : "null", missionMode,
                useOrbitHold, useSatSpec, scienceType, crewMode, crewCount));
        }

        protected override void OnSave(ConfigNode node)
        {
            int bodyId = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("targetBody", bodyId);
            node.AddValue("contractTitle", contractTitle);
            node.AddValue("contractDesc", contractDesc);
            node.AddValue("missionMode", (int)missionMode);
            node.AddValue("altMeters", altMeters);
            node.AddValue("incDeg", incDeg);
            node.AddValue("useOrbitHold", useOrbitHold);
            node.AddValue("orbitHoldSeconds", orbitHoldSeconds);
            node.AddValue("useSatSpec", useSatSpec);
            node.AddValue("satType", satType);
            node.AddValue("satFreq", satFreq);
            node.AddValue("scienceType", (int)scienceType);
            node.AddValue("scienceSeconds", scienceSeconds);
            node.AddValue("crewMode", (int)crewMode);
            node.AddValue("crewCount", crewCount);
            node.AddValue("useTourists", useTourists);
            node.AddValue("touristCount", touristCount);
            node.AddValue("repairBonus", repairBonus);
            node.AddValue("plantFlag", plantFlag);
            node.AddValue("returnHome", returnHome);
            node.AddValue("useDocking", useDocking);
            node.AddValue("dockTwoLaunch", dockTwoLaunch);
            node.AddValue("dockVesselId", dockVesselId ?? string.Empty);
            node.AddValue("dockVesselName", dockVesselName ?? "Target Vessel");
            node.AddValue("useEvaAttach", useEvaAttach);
            node.AddValue("evaVesselPersistentId", evaVesselPersistentId);
            node.AddValue("evaVesselName", evaVesselName ?? "Target Satellite");
            node.AddValue("evaPartName", evaPartName ?? "solarPanels5");
            node.AddValue("usePhase", usePhase);
            node.AddValue("phaseAnchorPersistentId", phaseAnchorPersistentId);
            node.AddValue("phaseAnchorName", phaseAnchorName ?? "Anchor Satellite");
            node.AddValue("phaseDeg", phaseDeg);
            node.AddValue("tightOrbit", tightOrbit);
            node.AddValue("rushDeadline", rushDeadline);
            node.AddValue("overCapacityBonus", overCapacityBonus);
            node.AddValue("overCapacityAwarded", overCapacityAwarded);
            node.AddValue("hasReachedOrbit", hasReachedOrbit);

            for (int i = 0; i < activeExtensionModuleIds.Count; i++)
            {
                string extId = activeExtensionModuleIds[i];
                ConfigNode extNode;
                if (!extensionModuleStates.TryGetValue(extId, out extNode) || extNode == null)
                {
                    extNode = new ConfigNode("MC3_EXT_MODULE");
                    extNode.AddValue("id", extId);
                }
                node.AddNode(extNode);
            }
        }
    }

    // MC3-REVIEW: ConfigNode preset store saved to PluginData/ModularMissionPresets.cfg (safe from ModuleManager & mod updates).
    internal static class ModularMissionPresetStore
    {
        internal sealed class PresetEntry
        {
            public string Name;
            public ConfigNode Node;
        }

        private static string PresetsFilePath => Path.Combine(
            KSPUtil.ApplicationRootPath, "GameData", "Missioncontroller", "PluginData", "ModularMissionPresets.cfg");

        internal static List<PresetEntry> LoadAll()
        {
            List<PresetEntry> list = new List<PresetEntry>();
            try
            {
                string path = PresetsFilePath;
                if (!File.Exists(path))
                    return list;

                ConfigNode root = ConfigNode.Load(path);
                if (root == null)
                    return list;

                ConfigNode[] nodes = root.GetNodes("MODULAR_PRESET");
                for (int i = 0; i < nodes.Length; i++)
                {
                    string name = nodes[i].GetValue("name");
                    if (!string.IsNullOrEmpty(name))
                        list.Add(new PresetEntry { Name = name, Node = nodes[i] });
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MCE] Failed loading ModularMissionPresets.cfg: " + ex.Message);
            }
            return list;
        }

        internal static void SaveCurrent(string presetName)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                return;

            string cleanName = presetName.Trim();
            List<PresetEntry> entries = LoadAll();
            entries.RemoveAll(e => string.Equals(e.Name, cleanName, StringComparison.OrdinalIgnoreCase));

            ConfigNode node = new ConfigNode("MODULAR_PRESET");
            node.AddValue("name", cleanName);
            node.AddValue("bodyIdx", SaveInfo.ModularMissionBodyIDX);
            node.AddValue("mode", (int)SaveInfo.ModularMode);
            node.AddValue("altMeters", SaveInfo.ModularAltMeters);
            node.AddValue("incDeg", SaveInfo.ModularIncDeg);
            node.AddValue("useOrbitHold", SaveInfo.ModularUseOrbitHold);
            node.AddValue("orbitHoldSeconds", SaveInfo.ModularOrbitHoldSeconds);
            node.AddValue("useSatSpec", SaveInfo.ModularUseSatSpec);
            node.AddValue("satType", SaveInfo.ModularSatType);
            node.AddValue("satFreq", SaveInfo.ModularSatFreq);
            node.AddValue("science", (int)SaveInfo.ModularScience);
            node.AddValue("scienceSeconds", SaveInfo.ModularScienceSeconds);
            node.AddValue("crewMode", (int)SaveInfo.ModularCrew);
            node.AddValue("crewCount", SaveInfo.ModularCrewCount);
            node.AddValue("useTourists", SaveInfo.ModularUseTourists);
            node.AddValue("touristCount", SaveInfo.ModularTouristCount);
            node.AddValue("repairBonus", SaveInfo.ModularRepairBonus);
            node.AddValue("plantFlag", SaveInfo.ModularPlantFlag);
            node.AddValue("returnHome", SaveInfo.ModularReturnHome);
            node.AddValue("useDocking", SaveInfo.ModularUseDocking);
            node.AddValue("dockTwoLaunch", SaveInfo.ModularDockTwoLaunch);
            node.AddValue("dockVesselId", SaveInfo.ModularDockVesselId ?? string.Empty);
            node.AddValue("dockVesselName", SaveInfo.ModularDockVesselName ?? "None Loaded");
            node.AddValue("useEvaAttach", SaveInfo.ModularUseEvaAttach);
            node.AddValue("evaVesselPersistentId", SaveInfo.ModularEvaVesselPersistentId);
            node.AddValue("evaVesselName", SaveInfo.ModularEvaVesselName ?? "None Loaded");
            node.AddValue("evaPartName", SaveInfo.ModularEvaPartName ?? "solarPanels5");
            node.AddValue("usePhase", SaveInfo.ModularUsePhase);
            node.AddValue("phaseAnchorPersistentId", SaveInfo.ModularPhaseAnchorPersistentId);
            node.AddValue("phaseAnchorName", SaveInfo.ModularPhaseAnchorName ?? "Anchor Satellite");
            node.AddValue("phaseDeg", SaveInfo.ModularPhaseDeg);
            node.AddValue("tightOrbit", SaveInfo.ModularTightOrbit);
            node.AddValue("rushDeadline", SaveInfo.ModularRushDeadline);
            node.AddValue("overCapacityBonus", SaveInfo.ModularOverCapacityBonus);
            node.AddValue("title", SaveInfo.ModularMissionName);
            node.AddValue("desc", SaveInfo.ModularMissionDesc);

            entries.Add(new PresetEntry { Name = cleanName, Node = node });
            WriteAll(entries);
        }

        internal static void Delete(string presetName)
        {
            List<PresetEntry> entries = LoadAll();
            entries.RemoveAll(e => string.Equals(e.Name, presetName, StringComparison.OrdinalIgnoreCase));
            WriteAll(entries);
        }

        internal static void Apply(PresetEntry entry)
        {
            if (entry?.Node == null)
                return;

            ConfigNode n = entry.Node;
            if (int.TryParse(n.GetValue("bodyIdx"), out int b)) SaveInfo.ModularMissionBodyIDX = Tools.GetSafeBodyIndex(b);
            if (int.TryParse(n.GetValue("mode"), out int m)) SaveInfo.ModularMode = (SaveInfo.ModularMissionMode)Math.Max(0, Math.Min(3, m));
            if (double.TryParse(n.GetValue("altMeters"), out double alt)) SaveInfo.ModularAltMeters = alt;
            if (double.TryParse(n.GetValue("incDeg"), out double inc)) SaveInfo.ModularIncDeg = inc;
            if (bool.TryParse(n.GetValue("useOrbitHold"), out bool uh)) SaveInfo.ModularUseOrbitHold = uh;
            if (double.TryParse(n.GetValue("orbitHoldSeconds"), out double ohs)) SaveInfo.ModularOrbitHoldSeconds = ohs;
            if (bool.TryParse(n.GetValue("useSatSpec"), out bool us)) SaveInfo.ModularUseSatSpec = us;
            string st = n.GetValue("satType");
            if (!string.IsNullOrEmpty(st)) SaveInfo.ModularSatType = st;
            if (float.TryParse(n.GetValue("satFreq"), out float sf)) SaveInfo.ModularSatFreq = sf;
            if (int.TryParse(n.GetValue("science"), out int sc)) SaveInfo.ModularScience = (SaveInfo.ModularScienceType)Math.Max(0, Math.Min(4, sc));
            if (double.TryParse(n.GetValue("scienceSeconds"), out double ss)) SaveInfo.ModularScienceSeconds = ss;
            if (int.TryParse(n.GetValue("crewMode"), out int cm)) SaveInfo.ModularCrew = (SaveInfo.ModularCrewMode)Math.Max(0, Math.Min(3, cm));
            if (int.TryParse(n.GetValue("crewCount"), out int cc)) SaveInfo.ModularCrewCount = cc;
            if (bool.TryParse(n.GetValue("useTourists"), out bool ut)) SaveInfo.ModularUseTourists = ut;
            else SaveInfo.ModularUseTourists = SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Tourists;
            if (int.TryParse(n.GetValue("touristCount"), out int tc)) SaveInfo.ModularTouristCount = tc;
            else if (SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Tourists) SaveInfo.ModularTouristCount = SaveInfo.ModularCrewCount;
            if (SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Tourists) SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.Any;
            if (bool.TryParse(n.GetValue("repairBonus"), out bool rb)) SaveInfo.ModularRepairBonus = rb;
            if (bool.TryParse(n.GetValue("plantFlag"), out bool pf)) SaveInfo.ModularPlantFlag = pf;
            if (bool.TryParse(n.GetValue("returnHome"), out bool rh)) SaveInfo.ModularReturnHome = rh;
            if (bool.TryParse(n.GetValue("useDocking"), out bool ud)) SaveInfo.ModularUseDocking = ud;
            if (bool.TryParse(n.GetValue("dockTwoLaunch"), out bool dtl)) SaveInfo.ModularDockTwoLaunch = dtl;
            string dvid = n.GetValue("dockVesselId");
            if (dvid != null) SaveInfo.ModularDockVesselId = dvid;
            string dvname = n.GetValue("dockVesselName");
            if (!string.IsNullOrEmpty(dvname)) SaveInfo.ModularDockVesselName = dvname;
            if (bool.TryParse(n.GetValue("useEvaAttach"), out bool uea)) SaveInfo.ModularUseEvaAttach = uea;
            if (uint.TryParse(n.GetValue("evaVesselPersistentId"), out uint epid)) SaveInfo.ModularEvaVesselPersistentId = epid;
            string evname = n.GetValue("evaVesselName");
            if (!string.IsNullOrEmpty(evname)) SaveInfo.ModularEvaVesselName = evname;
            string epname = n.GetValue("evaPartName");
            if (!string.IsNullOrEmpty(epname)) SaveInfo.ModularEvaPartName = epname;
            if (bool.TryParse(n.GetValue("usePhase"), out bool uph)) SaveInfo.ModularUsePhase = uph;
            if (uint.TryParse(n.GetValue("phaseAnchorPersistentId"), out uint paid)) SaveInfo.ModularPhaseAnchorPersistentId = paid;
            string paname = n.GetValue("phaseAnchorName");
            if (!string.IsNullOrEmpty(paname)) SaveInfo.ModularPhaseAnchorName = paname;
            if (double.TryParse(n.GetValue("phaseDeg"), out double pdeg)) SaveInfo.ModularPhaseDeg = pdeg;
            if (bool.TryParse(n.GetValue("tightOrbit"), out bool to)) SaveInfo.ModularTightOrbit = to;
            if (bool.TryParse(n.GetValue("rushDeadline"), out bool rd)) SaveInfo.ModularRushDeadline = rd;
            if (bool.TryParse(n.GetValue("overCapacityBonus"), out bool ocb)) SaveInfo.ModularOverCapacityBonus = ocb;
            string t = n.GetValue("title");
            if (!string.IsNullOrEmpty(t)) SaveInfo.ModularMissionName = t;
            string d = n.GetValue("desc");
            if (!string.IsNullOrEmpty(d)) SaveInfo.ModularMissionDesc = d;
            SaveInfo.EnsureModularMissionDefaults();
        }

        private static void WriteAll(List<PresetEntry> entries)
        {
            try
            {
                string path = PresetsFilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                ConfigNode root = new ConfigNode("MODULAR_MISSION_PRESETS");
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i]?.Node != null)
                        root.AddNode(entries[i].Node);
                }
                root.Save(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MCE] Failed saving ModularMissionPresets.cfg: " + ex.Message);
            }
        }
    }
}
