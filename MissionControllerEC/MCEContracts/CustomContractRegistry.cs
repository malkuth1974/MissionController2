using System;
using System.Collections.Generic;
using System.Linq;
using Contracts;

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

            return ResearchAndDevelopment.GetTechnologyState(RequiredTechId) == RDTech.State.Available;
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
                    return new CustomContractPreview
                    {
                        PlayerTitle = SaveInfo.ComSatContractName,
                        TargetBody = body,
                        BaseAdvance = 8000,
                        BaseCompletion = 48000,
                        BaseFailure = 48000,
                        BaseScience = 0f,
                        RepRange = "15 - 25",
                        Summary = string.Format(
                            "• Place an uncrewed satellite around {0}\n" +
                            "• Target Orbit Ring (Map View): ~{1:N0} m altitude, Inclination {2:0.#}°\n" +
                            "• Hold target orbit for the timer; Repair Panel is an optional bonus (in orbit)",
                            body != null ? body.bodyName : "Target",
                            SaveInfo.comSatmaxOrbital,
                            SaveInfo.comSatminOrbital),
                        IsValid = SaveInfo.ComSatValid,
                        InvalidReason = "Enter a contract title and description."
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
                DrawConfigUI = ui => ui.DrawSpaceStationFields()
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
                    int tourists = SaveInfo.transferTouristTrue ? SaveInfo.transferTouristAmount : 0;
                    string vesselSummary = string.IsNullOrEmpty(SaveInfo.crewVesName) || SaveInfo.crewVesName == "None Loaded"
                        ? "No station/base selected"
                        : SaveInfo.crewVesName;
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
                            body != null ? body.bodyName : "Target",
                            SaveInfo.crewAmount,
                            tourists > 0 ? string.Format(" + {0} tourist(s)", tourists) : "",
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
        }
    }
}
