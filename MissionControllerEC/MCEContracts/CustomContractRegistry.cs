using System;
using System.Collections.Generic;
using System.Linq;
using Contracts;
using MissionControllerEC.MCEParameters;

namespace MissionControllerEC.MCEContracts
{
    /// <summary>
    /// Live summary and validation snapshot for a custom contract tab in <see cref="ContractBuilderWindow"/>.
    /// </summary>
    internal sealed class CustomContractPreview
    {
        public string PlayerTitle;
        public CelestialBody TargetBody;
        public double BaseAdvance;
        public double BaseCompletion;
        public double BaseFailure;
        public float BaseScience;
        public string RepRange;
        public string Summary;
        public bool IsValid;
        public string InvalidReason;
    }

    /// <summary>
    /// Declarative registration record describing one custom contract type.
    /// Registering a definition here automatically wires up Contract Builder tabs, Finance Committee bids,
    /// preview/status bars, and Contract Filter exclusions.
    /// </summary>
    internal sealed class CustomContractDefinition
    {
        public string Id;
        public string TabLabel;
        public string DisplayTitle;
        public Type ContractType;
        public string RequiredTechId;
        public string TechWarning;
        public Func<bool> IsPending;
        public Action<bool> SetPending;
        public Action EnsureDefaults;
        public Action ResetDefaults;
        public Func<CustomContractPreview> BuildPreview;
        public Action<ContractBuilderWindow> DrawConfigUI;
        public Action<ContractBuilderWindow> OnTabSelected;

        internal Contract FindExistingContract()
        {
            if (ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null || ContractType == null)
                return null;

            return ContractSystem.Instance.Contracts.FirstOrDefault(c =>
                c != null &&
                c.GetType() == ContractType &&
                (c.ContractState == Contract.State.Offered || c.ContractState == Contract.State.Active));
        }

        internal bool MeetsTechRequirement()
        {
            if (string.IsNullOrEmpty(RequiredTechId) || ResearchAndDevelopment.Instance == null)
                return true;

            return Tools.IsTechUnlocked(RequiredTechId);
        }
    }

    /// <summary>
    /// Central registry of all MCE Custom Contract definitions.
    /// To add a new custom contract in the future:
    /// 1. Subclass <see cref="CustomContractBase"/>.
    /// 2. Add a <see cref="CustomContractDefinition"/> entry in <see cref="RegisterBuiltInDefinitions"/> (or call <see cref="Register"/>).
    /// Tabs, Finance Committee bidding, Mission Control injection, and filter exclusions work automatically.
    /// </summary>
    internal static class CustomContractRegistry
    {
        private static readonly List<CustomContractDefinition> DefinitionsList = new List<CustomContractDefinition>();
        private static readonly HashSet<Type> RegisteredTypes = new HashSet<Type>();
        private static bool initialized;

        /// <summary>
        /// Temporarily set while generating candidate bids so contracts can be constructed on demand
        /// without arming background polling flags.
        /// </summary>
        internal static Type ActiveGeneratingType { get; set; }

        internal static IReadOnlyList<CustomContractDefinition> Definitions
        {
            get
            {
                EnsureInitialized();
                return DefinitionsList;
            }
        }

        internal static bool IsCustomContractType(Type t)
        {
            if (t == null)
                return false;

            EnsureInitialized();
            return RegisteredTypes.Contains(t) || t.IsSubclassOf(typeof(CustomContractBase));
        }

        internal static bool IsGenerationAllowed(Type contractType, bool legacyPendingFlag)
        {
            if (contractType != null && ActiveGeneratingType == contractType)
                return true;

            return legacyPendingFlag;
        }

        internal static void Register(CustomContractDefinition definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.Id) || definition.ContractType == null)
                return;

            int existingIdx = DefinitionsList.FindIndex(d => string.Equals(d.Id, definition.Id, StringComparison.OrdinalIgnoreCase));
            if (existingIdx >= 0)
                DefinitionsList[existingIdx] = definition;
            else
                DefinitionsList.Add(definition);

            RegisteredTypes.Add(definition.ContractType);
        }

        internal static void EnsureAllDefaults(string defaultResourceName)
        {
            SaveInfo.EnsureComSatDefaults();
            SaveInfo.EnsureLandingOrbitDefaults();
            SaveInfo.EnsureBuildSpaceStationDefaults();
            SaveInfo.EnsureCrewTransferDefaults();
            SaveInfo.EnsureResourceSupplyDefaults(defaultResourceName);
            SaveInfo.EnsureSampleReturnDefaults();
        }

        internal static int CountPendingLegacyOffers()
        {
            EnsureInitialized();
            int count = 0;
            for (int i = 0; i < DefinitionsList.Count; i++)
            {
                CustomContractDefinition def = DefinitionsList[i];
                if (def.IsPending != null && def.IsPending())
                    count++;
            }
            return count;
        }

        internal static void ClearAllPendingLegacyOffers()
        {
            EnsureInitialized();
            for (int i = 0; i < DefinitionsList.Count; i++)
            {
                DefinitionsList[i].SetPending?.Invoke(false);
            }
        }

        private static void EnsureInitialized()
        {
            if (initialized)
                return;

            initialized = true;
            RegisterBuiltInDefinitions();
        }

        private static void RegisterBuiltInDefinitions()
        {
            Register(new CustomContractDefinition
            {
                Id = "ComSat",
                TabLabel = "ComSat",
                DisplayTitle = "ComSat Network Mission",
                ContractType = typeof(BuildComNetwork),
                RequiredTechId = "advFlightControl",
                TechWarning = "Requires 'Adv. Flight Control' tech node.",
                IsPending = () => SaveInfo.ComSatContractOn,
                SetPending = v => SaveInfo.ComSatContractOn = v,
                EnsureDefaults = SaveInfo.EnsureComSatDefaults,
                ResetDefaults = SaveInfo.ResetComSatDefaults,
                BuildPreview = () =>
                {
                    CelestialBody body = Tools.GetSafeBody(SaveInfo.comSatBodyName);
                    string phaseLine = SaveInfo.comSatUsePhase && SaveInfo.comSatAnchorPersistentId != 0
                        ? string.Format("\n• Constellation Phasing: {0:0.#}° from {1} (±6° for 15m)",
                            SaveInfo.comSatPhaseDeg, SaveInfo.comSatAnchorName ?? "Anchor")
                        : "";
                    bool validComSat = SaveInfo.ComSatValid && (!SaveInfo.comSatUsePhase || SaveInfo.comSatAnchorPersistentId != 0);
                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.ComSatContractName,
                        TargetBody = body,
                        BaseAdvance = 8000,
                        BaseCompletion = 48000 + (SaveInfo.comSatUsePhase ? 10000 : 0),
                        BaseFailure = 48000,
                        BaseScience = 0f,
                        RepRange = "15 - 25",
                        Summary = string.Format(
                            "• Place an uncrewed satellite around {0}\n" +
                            "• Target Orbit Ring (Map View): ~{1:N0} m altitude, Inclination {2:0.#}°{3}\n" +
                            "• Hold target orbit for the timer; Repair Panel is an optional bonus (in orbit)",
                            body != null ? body.bodyName : "Target",
                            SaveInfo.comSatmaxOrbital,
                            SaveInfo.comSatminOrbital,
                            phaseLine),
                        IsValid = validComSat,
                        InvalidReason = SaveInfo.comSatUsePhase && SaveInfo.comSatAnchorPersistentId == 0
                            ? "Select a circular orbiting Probe/Relay anchor satellite."
                            : "Enter a contract title and description."
                    };
                },
                DrawConfigUI = ui => ui.DrawComSatFields()
            });

            Register(new CustomContractDefinition
            {
                Id = "LandingOrbit",
                TabLabel = "Landing / Orbit",
                DisplayTitle = "Landing / Orbit Expedition",
                ContractType = typeof(CustomLandingOrbit),
                RequiredTechId = "survivability",
                TechWarning = "Requires 'Survivability' tech node.",
                IsPending = () => SaveInfo.OrbitLandingOn,
                SetPending = v => SaveInfo.OrbitLandingOn = v,
                EnsureDefaults = SaveInfo.EnsureLandingOrbitDefaults,
                ResetDefaults = SaveInfo.ResetLandingOrbitDefaults,
                BuildPreview = () =>
                {
                    CelestialBody body = Tools.GetSafeBody(SaveInfo.LandingOrbitIDX);
                    int tourists = SaveInfo.OrbitAllowCivs ? SaveInfo.LandingOrbitCivilians : 0;
                    bool isHomeLanding = !SaveInfo.IsOrbitOrLanding && body != null && Planetarium.fetch != null && body.Equals(Planetarium.fetch.Home);
                    string bonusLine = isHomeLanding
                        ? "\n• Optional Flight Bonuses: Suborbital (+$4k+), Orbit (+$10k+), High Orbit >250 km (+$22k+) scaled by tourists"
                        : "";
                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.LandingOrbitName,
                        TargetBody = body,
                        BaseAdvance = 10000,
                        BaseCompletion = 62000,
                        BaseFailure = 62000,
                        BaseScience = 0f,
                        RepRange = "15 - 30",
                        Summary = string.Format(
                            "• {0} {1} with {2} crew{3}\n" +
                            "• Zero Kerbal deaths permitted\n" +
                            "• Base mission pays 0 Sci; Science Grants & PR Bids can add bonus Science or Rep{4}",
                            SaveInfo.IsOrbitOrLanding ? "Enter orbit around" : "Land safely on",
                            body != null ? body.bodyName : "Target",
                            SaveInfo.LandingOrbitCrew,
                            tourists > 0 ? string.Format(" and {0} tourist(s) (return to Kerbin)", tourists) : "",
                            bonusLine),
                        IsValid = SaveInfo.LandingOrbitValid,
                        InvalidReason = "Enter a contract title and description."
                    };
                },
                DrawConfigUI = ui => ui.DrawLandingOrbitFields()
            });

            Register(new CustomContractDefinition
            {
                Id = "SpaceStation",
                TabLabel = "Space Station",
                DisplayTitle = "Build Space Station",
                ContractType = typeof(CustomBuildStation),
                RequiredTechId = "spaceExploration",
                TechWarning = "Requires 'Space Exploration' tech node.",
                IsPending = () => SaveInfo.BuildSpaceStationOn,
                SetPending = v => SaveInfo.BuildSpaceStationOn = v,
                EnsureDefaults = SaveInfo.EnsureBuildSpaceStationDefaults,
                ResetDefaults = SaveInfo.ResetBuildSpaceStationDefaults,
                BuildPreview = () =>
                {
                    if (SaveInfo.BuildStationExpandMode)
                    {
                        Vessel station = CrewTransferVesselHelper.FindStationVessel(
                            0, 0, SaveInfo.BuildStationTargetVesselId, SaveInfo.BuildStationTargetVesselName);
                        CelestialBody stationBody = station != null && station.mainBody != null
                            ? station.mainBody
                            : Tools.GetSafeBody(SaveInfo.BuildSpaceStationIDX);

                        StationExpansionMath.ExpansionRequirements req = new StationExpansionMath.ExpansionRequirements
                        {
                            CrewSeats = SaveInfo.BuildStationExpandCrewSeats,
                            SolarGenerators = SaveInfo.BuildStationExpandSolarCount,
                            EcCapacity = SaveInfo.BuildStationExpandEcCapacity,
                            DockingPorts = SaveInfo.BuildStationExpandDockingPorts,
                            FuelCapacity = SaveInfo.BuildStationExpandFuelCapacity,
                            SpecialtyType = (int)SaveInfo.BuildStationExpandSpecialty
                        };

                        StationExpansionMath.ComputeExpansionEconomy(
                            req, 1f, out double adv, out double comp, out double fail, out float minRep, out float maxRep);

                        bool hasTarget = !string.IsNullOrEmpty(SaveInfo.BuildStationTargetVesselId) && station != null;
                        bool hasDelta = StationExpansionMath.HasAnyRequirement(req);
                        bool validExpand = hasTarget && hasDelta && SaveInfo.BuildSpaceStationValid;
                        string invalidReason = !hasTarget
                            ? "Select an existing Station or Base in flight to expand."
                            : (!hasDelta
                                ? "Configure at least one expansion delta (+Seats, +Power, +EC, +Ports, +Fuel, or Specialty)."
                                : "Enter a contract title and description.");

                        return new CustomContractPreview
                        {
                            PlayerTitle = SaveInfo.BuildSpaceStationName,
                            TargetBody = stationBody,
                            BaseAdvance = adv,
                            BaseCompletion = comp,
                            BaseFailure = fail,
                            BaseScience = 0f,
                            RepRange = string.Format("{0:0.#} - {1:0.#}", minRep, maxRep),
                            Summary = string.Format(
                                "• Expand existing station: {0} ({1})\n" +
                                "• Required Net Additions: {2}\n" +
                                "• Supports multi-launch docking; measured as net gain above baseline",
                                hasTarget ? CrewTransferVesselHelper.CleanVesselName(station.vesselName) : (SaveInfo.BuildStationTargetVesselName ?? "None Selected"),
                                stationBody != null ? stationBody.bodyName : "Target",
                                StationExpansionMath.BuildRequirementSummary(req)),
                            IsValid = validExpand,
                            InvalidReason = invalidReason
                        };
                    }

                    CelestialBody body = Tools.GetSafeBody(SaveInfo.BuildSpaceStationIDX);
                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.BuildSpaceStationName,
                        TargetBody = body,
                        BaseAdvance = 15000,
                        BaseCompletion = 75000,
                        BaseFailure = 75000,
                        BaseScience = 0f,
                        RepRange = "15 - 30",
                        Summary = string.Format(
                            "• Launch a new station into orbit around {0}\n" +
                            "• Station crew capacity >= {1} Kerbals\n" +
                            "• Objective bonuses scale per crew seat (+$5,000, +5 Rep each)\n" +
                            "• Over-Capacity Bonus: extra seats beyond {1} pay +$5,000 Funds & +1 Rep each (planet-scaled, capped at +{2} extra seats)",
                            body != null ? body.bodyName : "Target",
                            SaveInfo.BuildSpaceStationCrewAmount,
                            Math.Max(1, SaveInfo.BuildSpaceStationCrewAmount) * 2),
                        IsValid = SaveInfo.BuildSpaceStationValid,
                        InvalidReason = "Enter a contract title and description."
                    };
                },
                DrawConfigUI = ui => ui.DrawSpaceStationFields(),
                OnTabSelected = ui => ui.RefreshVesselsFromRegistry()
            });

            Register(new CustomContractDefinition
            {
                Id = "CrewTransfer",
                TabLabel = "Crew Transfer",
                DisplayTitle = "Station / Base Crew Transfer",
                ContractType = typeof(CustomCrewTransfer),
                RequiredTechId = "advFlightControl",
                TechWarning = "Requires 'Adv. Flight Control' tech node.",
                IsPending = () => SaveInfo.crewContractOn,
                SetPending = v => SaveInfo.crewContractOn = v,
                EnsureDefaults = SaveInfo.EnsureCrewTransferDefaults,
                ResetDefaults = SaveInfo.ResetCrewTransferDefaults,
                BuildPreview = () =>
                {
                    CelestialBody body = Tools.GetSafeBody(SaveInfo.crewBodyIDX);
                    string bodyName = body != null ? Tools.GetCleanBodyName(body) : "Target";
                    int tourists = (SaveInfo.crewTransferMode != SaveInfo.CrewTransferMode.OneWayDelivery && SaveInfo.transferTouristTrue)
                        ? SaveInfo.transferTouristAmount
                        : 0;
                    string vesselSummary = string.IsNullOrEmpty(SaveInfo.crewVesName) || SaveInfo.crewVesName == "None Loaded"
                        ? "No station/base selected"
                        : SaveInfo.crewVesName;
                    string touristText = tourists > 0 ? string.Format(" + {0} tourist(s)", tourists) : string.Empty;

                    if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                    {
                        string arrivalStep = "Keep delivered crew aboard the station or base (no return trip required)";

                        return new CustomContractPreview
                        {
                            PlayerTitle = SaveInfo.crewTransferName,
                            TargetBody = body,
                            BaseAdvance = 6000,
                            BaseCompletion = 38000,
                            BaseFailure = 38000,
                            BaseScience = 0f,
                            RepRange = "12 - 24",
                            Summary = string.Format(
                                "• Launch {0} fresh crew and dock at {1} around {2}\n• {3}",
                                SaveInfo.crewAmount,
                                vesselSummary,
                                bodyName,
                                arrivalStep),
                            IsValid = ContractBuilderWindow.HasTrackedVessels && SaveInfo.CrewTransferValid,
                            InvalidReason = !ContractBuilderWindow.HasTrackedVessels
                                ? "No stations or bases found in flight."
                                : "Enter a title, description, and at least 1 crew member to deliver."
                        };
                    }

                    if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.CrewRotation)
                    {
                        int stationCrew = CrewTransferVesselHelper.CountNonTouristCrewByVesselId(SaveInfo.crewVesid);
                        int returnCount = Math.Min(SaveInfo.crewAmount, Math.Max(0, stationCrew));
                        string overlapStep = SaveInfo.crewTime > 0
                            ? string.Format("Complete {0} handover overlap, then swap crews\n• ", Tools.formatTime(SaveInfo.crewTime))
                            : string.Empty;

                        return new CustomContractPreview
                        {
                            PlayerTitle = SaveInfo.crewTransferName,
                            TargetBody = body,
                            BaseAdvance = 10000,
                            BaseCompletion = 62000,
                            BaseFailure = 62000,
                            BaseScience = 0f,
                            RepRange = "18 - 36",
                            Summary = string.Format(
                                "• Launch {0} relief crew{1} and dock at {2} around {3}\n• {4}Keep {0} relief aboard and land {5} outgoing crew on Kerbin",
                                SaveInfo.crewAmount,
                                touristText,
                                vesselSummary,
                                bodyName,
                                overlapStep,
                                returnCount),
                            IsValid = ContractBuilderWindow.HasTrackedVessels && SaveInfo.CrewTransferValid && stationCrew > 0,
                            InvalidReason = !ContractBuilderWindow.HasTrackedVessels
                                ? "No stations or bases found in flight."
                                : (stationCrew <= 0
                                    ? "Selected station or base has no crew aboard to rotate. Choose a crewed target or switch to One-Way Delivery."
                                    : "Enter a title, description, and at least 1 relief crew member.")
                        };
                    }

                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.crewTransferName,
                        TargetBody = body,
                        BaseAdvance = 8000,
                        BaseCompletion = 52000,
                        BaseFailure = 52000,
                        BaseScience = 0f,
                        RepRange = "15 - 30",
                        Summary = string.Format(
                            "• Dock with {0} around {1} ({2} crew{3})\n" +
                            "• Stay docked for {4}, then land safely back on Kerbin",
                            vesselSummary,
                            bodyName,
                            SaveInfo.crewAmount,
                            touristText,
                            Tools.formatTime(SaveInfo.crewTime)),
                        IsValid = ContractBuilderWindow.HasTrackedVessels && SaveInfo.CrewTransferValid,
                        InvalidReason = !ContractBuilderWindow.HasTrackedVessels
                            ? "No stations or bases found in flight."
                            : "Enter a title, description, and at least 1 crew or tourist."
                    };
                },
                DrawConfigUI = ui => ui.DrawCrewTransferFields(),
                OnTabSelected = ui => ui.RefreshVesselsFromRegistry()
            });

            Register(new CustomContractDefinition
            {
                Id = "SampleReturn",
                TabLabel = "Sample Return",
                DisplayTitle = "Planetary Sample Return",
                ContractType = typeof(CustomSampleReturn),
                RequiredTechId = "survivability",
                TechWarning = "Requires 'Survivability' tech node.",
                IsPending = () => SaveInfo.SampleReturnOn,
                SetPending = v => SaveInfo.SampleReturnOn = v,
                EnsureDefaults = SaveInfo.EnsureSampleReturnDefaults,
                ResetDefaults = SaveInfo.ResetSampleReturnDefaults,
                BuildPreview = () =>
                {
                    CelestialBody body = Tools.GetSafeBody(SaveInfo.SampleReturnBodyIDX);
                    CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
                    bool automated = SaveInfo.SampleReturnAutomated;
                    int crew = automated ? 0 : Math.Max(1, SaveInfo.SampleReturnCrew);
                    bool validBody = body != null && body != home && body.hasSolidSurface && !body.isStar;
                    string homeName = home != null ? home.bodyName : "Kerbin";
                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.SampleReturnName,
                        TargetBody = body,
                        BaseAdvance = automated ? 9000 : 12000,
                        BaseCompletion = automated ? 54000 : 72000,
                        BaseFailure = automated ? 54000 : 72000,
                        BaseScience = 0f,
                        RepRange = automated ? "14 - 26" : "18 - 32",
                        Summary = string.Format(
                            "• Land {0} on {1}\n" +
                            "• Collect a surface sample / run an experiment on {1} (must be RECOVERED, transmitting does not count)\n" +
                            "• Return safely to {2} (cheaper Automated Probe mode uses 0 crew)",
                            automated ? "an automated probe (0 crew)" : string.Format("a crewed lander ({0} crew)", crew),
                            body != null ? body.bodyName : "Target",
                            homeName),
                        IsValid = SaveInfo.SampleReturnValid,
                        InvalidReason = !validBody
                            ? "Select any solid planet or moon other than your homeworld (no gas giants)."
                            : "Enter a contract title and description."
                    };
                },
                DrawConfigUI = ui => ui.DrawSampleReturnFields()
            });

            Register(new CustomContractDefinition
            {
                Id = "ResourceSupply",
                TabLabel = "Supply",
                DisplayTitle = "Station / Base Resource Supply",
                ContractType = typeof(CustomSupply),
                RequiredTechId = "advFlightControl",
                TechWarning = "Requires 'Adv. Flight Control' tech node.",
                IsPending = () => SaveInfo.supplyContractOn,
                SetPending = v => SaveInfo.supplyContractOn = v,
                EnsureDefaults = () => SaveInfo.EnsureResourceSupplyDefaults(ContractBuilderWindow.DefaultResourceFallback),
                ResetDefaults = () => SaveInfo.ResetResourceSupplyDefaults(ContractBuilderWindow.DefaultResourceFallback),
                BuildPreview = () =>
                {
                    CelestialBody body = Tools.GetSafeBody(SaveInfo.SupplyBodyIDX);
                    string vesselSummary = string.IsNullOrEmpty(SaveInfo.SupplyVesName) || SaveInfo.SupplyVesName == "None Loaded"
                        ? "No station/base selected"
                        : SaveInfo.SupplyVesName;
                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.SupplyContractName,
                        TargetBody = body,
                        BaseAdvance = 6000,
                        BaseCompletion = 38000,
                        BaseFailure = 38000,
                        BaseScience = 0f,
                        RepRange = "12 - 25",
                        Summary = string.Format(
                            "• Deliver {0:N0} units of {1} to {2} ({3})\n" +
                            "• Dock and transfer/verify resource supply in orbit or on the surface",
                            SaveInfo.supplyAmount,
                            SaveInfo.ResourceName,
                            vesselSummary,
                            body != null ? body.bodyName : "Target"),
                        IsValid = ContractBuilderWindow.HasTrackedVessels && SaveInfo.ResourceSupplyValid,
                        InvalidReason = !ContractBuilderWindow.HasTrackedVessels
                            ? "No stations or bases found in flight."
                            : "Enter a title, description, and amount >= 1."
                    };
                },
                DrawConfigUI = ui => ui.DrawResourceSupplyFields(),
                OnTabSelected = ui => ui.RefreshVesselsFromRegistry()
            });

            Register(new CustomContractDefinition
            {
                Id = "ModularMission",
                TabLabel = "Modular",
                DisplayTitle = "Modular Custom Mission",
                ContractType = typeof(CustomModularMission),
                RequiredTechId = "start",
                TechWarning = "Requires 'Start' tech node.",
                IsPending = () => SaveInfo.ModularMissionOn,
                SetPending = v => SaveInfo.ModularMissionOn = v,
                EnsureDefaults = SaveInfo.EnsureModularMissionDefaults,
                ResetDefaults = SaveInfo.ResetModularMissionDefaults,
                BuildPreview = () =>
                {
                    CelestialBody body = Tools.GetSafeBody(SaveInfo.ModularMissionBodyIDX);
                    CustomModularMission.ComputeBaseEconomy(
                        body,
                        SaveInfo.ModularMode,
                        SaveInfo.ModularUseOrbitHold,
                        SaveInfo.ModularUseSatSpec,
                        SaveInfo.ModularScience,
                        SaveInfo.ModularCrew,
                        SaveInfo.ModularCrewCount,
                        SaveInfo.ModularUseTourists,
                        SaveInfo.ModularTouristCount,
                        SaveInfo.ModularPlantFlag,
                        SaveInfo.ModularReturnHome,
                        SaveInfo.ModularUseDocking,
                        SaveInfo.ModularDockTwoLaunch,
                        SaveInfo.ModularUseEvaAttach,
                        SaveInfo.ModularUsePhase,
                        SaveInfo.ModularTightOrbit,
                        SaveInfo.ModularRushDeadline,
                        1f,
                        out double adv,
                        out double comp,
                        out double fail,
                        out float sci,
                        out float minRep,
                        out float maxRep);

                    int objCount = SaveInfo.GetModularObjectiveCount();
                    string invalid = string.Empty;
                    if (objCount < 1 || objCount > 4)
                        invalid = "Select 1 to 4 mission objectives (currently " + objCount + ").";
                    else if ((SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Landing ||
                              SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn) &&
                             (body == null || !body.hasSolidSurface))
                        invalid = "Landing mode requires a body with a solid surface.";
                    else if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit &&
                             (SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec ||
                              SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample))
                        invalid = "Surface science/samples require Landing or Landing + Return mode.";
                    else if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby &&
                             (SaveInfo.ModularUseOrbitHold || (SaveInfo.ModularScience != SaveInfo.ModularScienceType.None && SaveInfo.ModularScience != SaveInfo.ModularScienceType.StockScience)))
                        invalid = "Flyby mode only supports Stock Science (Space), Sat Spec, Crew/Tourists, and Repair Panel.";
                    else if (SaveInfo.ModularPlantFlag &&
                             (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit || SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby ||
                              SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.UncrewedProbe || (body != null && body.isHomeWorld)))
                        invalid = "Plant Flag requires a crewed Landing / Landing + Return on a non-home body.";
                    else if (SaveInfo.ModularReturnHome &&
                             (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn || (body != null && body.isHomeWorld)))
                        invalid = "Return Home is only for non-home Flyby, Orbit, or Landing modes (Landing + Return already includes it).";
                    else if (SaveInfo.ModularUseDocking && !SaveInfo.IsDockingPortUnlocked())
                        invalid = "Unlock a Docking Port in R&D first (Miniaturization).";
                    else if (SaveInfo.ModularUseDocking &&
                             (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby ||
                              (!SaveInfo.ModularDockTwoLaunch && string.IsNullOrEmpty(SaveInfo.ModularDockVesselId))))
                        invalid = "Docking requires 2-Launch Rendezvous or a target Station/Base in flight (not available in Flyby mode).";
                    else if (SaveInfo.ModularUseEvaAttach &&
                             (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby ||
                              SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.UncrewedProbe ||
                              SaveInfo.ModularEvaVesselPersistentId == 0))
                        invalid = "EVA Attach Part requires a crewed non-Flyby mission and an orbiting target vessel.";
                    else if (SaveInfo.ModularUsePhase &&
                             (SaveInfo.ModularMode != SaveInfo.ModularMissionMode.Orbit ||
                              SaveInfo.ModularPhaseAnchorPersistentId == 0))
                        invalid = "Constellation Phasing requires Orbit mode and a circular orbiting Probe/Relay anchor.";
                    else if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample &&
                             (SaveInfo.ModularMode != SaveInfo.ModularMissionMode.LandingAndReturn || (body != null && body.isHomeWorld)))
                        invalid = "Surface Sample requires Landing + Kerbin Return on a non-home body.";
                    else
                    {
                        string extInvalid = MC3Api.ValidateEnabledModularModules(body, SaveInfo.ModularMode);
                        if (!string.IsNullOrEmpty(extInvalid))
                            invalid = extInvalid;
                        else if (!SaveInfo.ModularMissionValid)
                            invalid = "Enter a valid mission title and description.";
                    }

                    List<string> lines = new List<string>();
                    string bodyName = body != null ? body.bodyName : "Target";
                    if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby)
                    {
                        double minFlybyKm = ((body != null && body.atmosphere ? body.atmosphereDepth : 20000.0) + 5000.0) / 1000.0;
                        double maxFlybyKm = Math.Max(minFlybyKm + 50.0, SaveInfo.ModularAltMeters / 1000.0);
                        lines.Add(string.Format("• Fly by {0} between {1:N0} km and {2:N0} km", bodyName, minFlybyKm, maxFlybyKm));
                    }
                    else if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit)
                        lines.Add(string.Format("• Reach orbit around {0} ({1:N0} km, {2:0.#}° inc)", bodyName, SaveInfo.ModularAltMeters / 1000.0, SaveInfo.ModularIncDeg));
                    else if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Landing)
                        lines.Add(string.Format("• Land safely on {0}", bodyName));
                    else
                        lines.Add(string.Format("• Land on {0} and return safely to Kerbin", bodyName));

                    if (SaveInfo.ModularUseOrbitHold)
                        lines.Add(string.Format("• Hold orbit for {0:0.#}h", SaveInfo.ModularOrbitHoldSeconds / 3600.0));
                    if (SaveInfo.ModularUseSatSpec)
                        lines.Add(string.Format("• Transmit Sat Spec: {0} @ {1:0.0} MHz", SaveInfo.ModularSatType, SaveInfo.ModularSatFreq));
                    if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.OrbitalIonization)
                        lines.Add(string.Format("• Orbital Ionization Scan ({0:0.#}h)", SaveInfo.ModularScienceSeconds / 3600.0));
                    else if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec)
                        lines.Add(string.Format("• Surface Mass Spec Scan ({0:0.#}h)", SaveInfo.ModularScienceSeconds / 3600.0));
                    else if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample)
                        lines.Add("• Recover Surface Sample at Kerbin");
                    else if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.StockScience)
                    {
                        bool inSpace = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit || SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby;
                        lines.Add(string.Format("• Collect Stock Science ({0} at {1})", inSpace ? "In Space" : "Landed", bodyName));
                    }

                    if (SaveInfo.ModularPlantFlag)
                        lines.Add(string.Format("• Plant a Flag on {0} (Stock)", bodyName));
                    if (SaveInfo.ModularReturnHome)
                        lines.Add("• Return Home & recover safely on Kerbin");
                    if (SaveInfo.ModularUseDocking)
                    {
                        if (SaveInfo.ModularDockTwoLaunch)
                            lines.Add(string.Format("• Launch 2 separate vessels & dock in orbit of {0}", bodyName));
                        else
                            lines.Add(string.Format("• Dock with {0}", SaveInfo.ModularDockVesselName ?? "Target Vessel"));
                    }
                    if (SaveInfo.ModularUseEvaAttach)
                        lines.Add(string.Format("• EVA-attach {0} to {1}", SaveInfo.ModularEvaPartName ?? "Part", SaveInfo.ModularEvaVesselName ?? "Target"));
                    if (SaveInfo.ModularUsePhase)
                        lines.Add(string.Format("• Constellation Phase: {0} from {1} (±6° for 15m)",
                            global::MissionControllerEC.MCEParameters.PhaseAngleParameter.FormatPhaseDirection(SaveInfo.ModularPhaseDeg),
                            SaveInfo.ModularPhaseAnchorName ?? "Anchor"));

                    if (SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.UncrewedProbe)
                        lines.Add("• Uncrewed Probe Only (0 crew)");
                    else if (SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Crewed)
                        lines.Add(string.Format("• Crewed Mission ({0} Kerbal{1})", SaveInfo.ModularCrewCount, SaveInfo.ModularCrewCount == 1 ? "" : "s"));
                    if (SaveInfo.ModularUseTourists)
                        lines.Add(string.Format("• Carry {0} VIP Tourist{1}", SaveInfo.ModularTouristCount, SaveInfo.ModularTouristCount == 1 ? "" : "s"));

                    if (SaveInfo.ModularRepairBonus)
                        lines.Add("• Optional: Include Repair Panel (+bonus)");

                    List<string> extSummaryLines = MC3Api.GetModularSummaryLines(body, SaveInfo.ModularMode);
                    for (int i = 0; i < extSummaryLines.Count; i++)
                        lines.Add(extSummaryLines[i]);

                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.ModularMissionName,
                        TargetBody = body,
                        BaseAdvance = adv,
                        BaseCompletion = comp,
                        BaseFailure = fail,
                        BaseScience = sci,
                        RepRange = string.Format("{0:0.#} - {1:0.#}", minRep, maxRep),
                        Summary = string.Join("\n", lines.ToArray()),
                        IsValid = SaveInfo.ModularMissionValid,
                        InvalidReason = invalid
                    };
                },
                DrawConfigUI = ui => ui.DrawModularMissionFields(),
                OnTabSelected = ui => ui.RefreshVesselsFromRegistry()
            });
        }
    }
}
