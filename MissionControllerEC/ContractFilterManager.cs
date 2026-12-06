using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Contracts;
using MissionControllerEC.MCEContracts;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC
{
    internal enum ContractSourceGroup
    {
        Stock = 0,
        MissionController = 1,
        Mod = 2
    }

    internal class ContractFilterEntry
    {
        public Type ContractType;
        public string FullName;
        public string DisplayName;
        public string SourceName;
        public ContractSourceGroup Group;
        public bool IsRegisteredInContractSystem;
    }

    /// <summary>
    /// Discovers all Stock, Mission Controller, and Mod Contract subclasses,
    /// syncs with KSP's in-game GameParameters (MCE_IntergratedSettings / MCE_IntergratedSettings2),
    /// and applies or restores ContractSystem.ContractTypes live without restarting KSP.
    /// </summary>
    internal static class ContractFilterManager
    {
        private static readonly HashSet<Type> InitialContractSystemSnapshot = new HashSet<Type>();
        private static readonly List<ContractFilterEntry> Catalog = new List<ContractFilterEntry>();
        private static bool snapshotCaptured;
        private static bool catalogBuilt;

        private static readonly Dictionary<string, string> FriendlyNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Stock KSP & Expansions
            { "Contracts.Templates.CollectScience", "Collect Science" },
            { "Contracts.Templates.GrandTour", "Grand Tour" },
            { "Contracts.Templates.OrbitalConstructionContract", "Orbital Construction" },
            { "Contracts.Templates.PartTest", "Part Test" },
            { "Contracts.Templates.PlantFlag", "Plant Flag" },
            { "Contracts.Templates.RecoverAsset", "Rescue / Recover Asset" },
            { "Contracts.Templates.RoverConstructionContract", "Rover Construction" },
            { "Contracts.Templates.VesselRepairContract", "Stock Vessel Repair" },
            { "Expansions.Serenity.Contracts.DeployedScienceContract", "Breaking Ground: Deployed Science" },
            { "Expansions.Serenity.Contracts.ROCScienceArmContract", "Breaking Ground: Surface Feature Scan" },
            { "Expansions.Serenity.Contracts.ROCScienceRetrievalContract", "Breaking Ground: Surface Sample Return" },
            { "FinePrint.Contracts.ARMContract", "Asteroid Redirect Mission" },
            { "FinePrint.Contracts.BaseContract", "Outpost / Base Construction" },
            { "FinePrint.Contracts.CometSampleContract", "Comet Sample" },
            { "FinePrint.Contracts.ExplorationContract", "World First / Exploration" },
            { "FinePrint.Contracts.ISRUContract", "Resource Extraction (ISRU)" },
            { "FinePrint.Contracts.SatelliteContract", "Stock Satellite Positioning" },
            { "FinePrint.Contracts.StationContract", "Space Station Construction" },
            { "FinePrint.Contracts.SurveyContract", "Survey / Waypoint" },
            { "FinePrint.Contracts.TourismContract", "Tourism Itinerary" },
            { "SentinelMission.CometDetectionContract", "Sentinel: Comet Detection" },
            { "SentinelMission.SentinelContract", "Sentinel: Asteroid Detection" },

            // Mission Controller Procedural Contracts
            { "MissionControllerEC.MCEContracts.MCE_Satellite_Contracts", "MCE Satellite Contracts" },
            { "MissionControllerEC.MCEContracts.EarlyContracts", "MCE Early Career Missions" },
            { "MissionControllerEC.MCEContracts.MCE_Repair_Goal", "MCE Satellite Repair" },
            { "MissionControllerEC.MCEContracts.MCE_Repair_Station", "MCE Station Repair" },
            { "MissionControllerEC.MCEContracts.MCE_orbital_Scan_Contract", "MCE Orbital Science Scan" },
            { "MissionControllerEC.MCEContracts.MCE_Lander_Research_Scan", "MCE Ground Mass Spectrometry" },
            { "MissionControllerEC.MCEContracts.MCE_Rover_Contracts", "MCE Rover Expedition" },
            { "MissionControllerEC.MCEContracts.RoverContractsDrive", "MCE Rover Ground Drive" },
            { "MissionControllerEC.MCEContracts.MCE_Constellation_Contract", "MCE Constellation Phasing" },
            { "MissionControllerEC.MCEContracts.MCE_DebrisSalvage_Contract", "MCE Kessler Debris Cleanup" }
        };

        // Cached legacy toggle states per current game so Difficulty Settings edits can be detected cleanly.
        private static Game cachedGame;
        private static bool lastInitialized;
        private static bool lastRescue, lastPartTest, lastSat, lastExplore, lastComet, lastSurvey;
        private static bool lastStation, lastBase, lastIsru, lastTourism, lastGrandTour;
        private static bool lastMceSat, lastMceOrbSci, lastMceGroundSci, lastMceRepair, lastMceEarly, lastMceRover, lastMceConstellation, lastMceDebrisSalvage;

        internal static IReadOnlyList<ContractFilterEntry> GetCatalog()
        {
            EnsureInitialized();
            return Catalog;
        }

        internal static void EnsureInitialized()
        {
            CaptureContractSystemSnapshot();
            if (!catalogBuilt)
                BuildCatalog();
        }

        internal static void ResetForGameLoad()
        {
            cachedGame = null;
            lastInitialized = false;
            CaptureContractSystemSnapshot();
            BuildCatalog();
            SyncFromDifficultySettings();
            ApplyFilters();
        }

        private static void CaptureContractSystemSnapshot()
        {
            if (ContractSystem.ContractTypes == null)
                return;

            if (!snapshotCaptured)
            {
                InitialContractSystemSnapshot.Clear();
                foreach (Type t in ContractSystem.ContractTypes)
                {
                    if (t != null)
                        InitialContractSystemSnapshot.Add(t);
                }
                snapshotCaptured = true;
            }
            else
            {
                // Include any newly registered types that might have appeared later
                foreach (Type t in ContractSystem.ContractTypes)
                {
                    if (t != null && !InitialContractSystemSnapshot.Contains(t))
                        InitialContractSystemSnapshot.Add(t);
                }
            }
        }

        private static void BuildCatalog()
        {
            Catalog.Clear();
            HashSet<Type> seen = new HashSet<Type>();
            Type contractBase = typeof(Contract);

            if (ContractSystem.ContractTypes != null)
            {
                foreach (Type t in ContractSystem.ContractTypes)
                    TryAddType(t, contractBase, seen);
            }

            foreach (Type t in InitialContractSystemSnapshot)
                TryAddType(t, contractBase, seen);

            // Scan all loaded assemblies (Stock + MCE + all Mods)
            if (AssemblyLoader.loadedAssemblies != null)
            {
                foreach (AssemblyLoader.LoadedAssembly loaded in AssemblyLoader.loadedAssemblies)
                {
                    if (loaded == null || loaded.assembly == null)
                        continue;
                    ScanAssembly(loaded.assembly, contractBase, seen);
                }
            }

            ScanAssembly(typeof(Contract).Assembly, contractBase, seen);
            ScanAssembly(typeof(ContractFilterManager).Assembly, contractBase, seen);

            Catalog.Sort((a, b) =>
            {
                int groupCmp = a.Group.CompareTo(b.Group);
                if (groupCmp != 0) return groupCmp;
                int srcCmp = string.Compare(a.SourceName, b.SourceName, StringComparison.OrdinalIgnoreCase);
                if (srcCmp != 0) return srcCmp;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            catalogBuilt = true;
        }

        private static void ScanAssembly(Assembly asm, Type contractBase, HashSet<Type> seen)
        {
            Type[] types;
            try
            {
                types = asm.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types;
            }
            catch
            {
                return;
            }

            if (types == null)
                return;

            foreach (Type t in types)
                TryAddType(t, contractBase, seen);
        }

        private static void TryAddType(Type t, Type contractBase, HashSet<Type> seen)
        {
            if (t == null || t.IsAbstract || !t.IsSubclassOf(contractBase))
                return;
            if (CustomContractRegistry.IsCustomContractType(t))
                return;
            if (!seen.Add(t))
                return;

            ContractSourceGroup group;
            string sourceName;
            ClassifyType(t, out group, out sourceName);

            Catalog.Add(new ContractFilterEntry
            {
                ContractType = t,
                FullName = t.FullName ?? t.Name,
                DisplayName = FormatDisplayName(t),
                SourceName = sourceName,
                Group = group,
                IsRegisteredInContractSystem = InitialContractSystemSnapshot.Contains(t)
            });
        }

        private static void ClassifyType(Type t, out ContractSourceGroup group, out string sourceName)
        {
            Assembly asm = t.Assembly;
            string asmName = asm != null ? asm.GetName().Name : string.Empty;

            if (asm == typeof(ContractFilterManager).Assembly)
            {
                group = ContractSourceGroup.MissionController;
                sourceName = "Mission Controller";
                return;
            }

            if (asm == typeof(Contract).Assembly ||
                asmName.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase) ||
                asmName.StartsWith("Squad", StringComparison.OrdinalIgnoreCase))
            {
                group = ContractSourceGroup.Stock;
                sourceName = "Stock (KSP)";
                return;
            }

            group = ContractSourceGroup.Mod;
            sourceName = string.IsNullOrEmpty(asmName) ? "Unknown Mod" : asmName;
        }

        private static string FormatDisplayName(Type t)
        {
            string fullName = t.FullName ?? t.Name;
            string mapped;
            if (FriendlyNames.TryGetValue(fullName, out mapped))
                return mapped;

            string raw = t.Name.Replace("_", " ");
            StringBuilder sb = new StringBuilder(raw.Length + 8);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (i > 0 && char.IsUpper(c) && raw[i - 1] != ' ' && !char.IsUpper(raw[i - 1]))
                    sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static MCE_IntergratedSettings GetSettings1()
        {
            return HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings>();
        }

        private static MCE_IntergratedSettings2 GetSettings2()
        {
            return HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings2>();
        }

        internal static bool IsContractEnabled(Type contractType)
        {
            if (contractType == null)
                return true;

            return IsContractEnabled(contractType.FullName ?? contractType.Name);
        }

        internal static bool IsContractEnabled(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
                return true;

            MCE_IntergratedSettings2 s2 = GetSettings2();
            if (s2 == null)
                return true;

            return !s2.DisabledContractTypes.Contains(fullName);
        }

        internal static void SetContractEnabled(Type contractType, bool enabled)
        {
            if (contractType == null)
                return;

            MCE_IntergratedSettings2 s2 = GetSettings2();
            if (s2 == null)
                return;

            string fullName = contractType.FullName ?? contractType.Name;
            if (enabled)
                s2.DisabledContractTypes.Remove(fullName);
            else
                s2.DisabledContractTypes.Add(fullName);

            SyncToLegacySettings();
            ApplyFilters();
        }

        internal static void SetMultipleEnabled(IEnumerable<ContractFilterEntry> entries, bool enabled)
        {
            MCE_IntergratedSettings2 s2 = GetSettings2();
            if (s2 == null || entries == null)
                return;

            foreach (ContractFilterEntry entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.FullName))
                    continue;

                if (enabled)
                    s2.DisabledContractTypes.Remove(entry.FullName);
                else
                    s2.DisabledContractTypes.Add(entry.FullName);
            }

            SyncToLegacySettings();
            ApplyFilters();
        }

        /// <summary>
        /// Syncs legacy checkboxes in MCE_IntergratedSettings / MCE_IntergratedSettings2 into DisabledContractTypes
        /// (on initial legacy-save migration or whenever the player changes them in Difficulty Settings).
        /// </summary>
        internal static void SyncFromDifficultySettings()
        {
            MCE_IntergratedSettings s1 = GetSettings1();
            MCE_IntergratedSettings2 s2 = GetSettings2();
            if (s1 == null || s2 == null)
                return;

            bool isNewGameContext = !lastInitialized || cachedGame != HighLogic.CurrentGame;
            bool migrateLegacy = isNewGameContext && !s2.HasSavedDynamicFilter;

            ApplyLegacyFlag(s2, "Contracts.Templates.RecoverAsset", s2.RescueKerbalContracts, ref lastRescue, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "Contracts.Templates.PartTest", s2.PartTestContracts, ref lastPartTest, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.SatelliteContract", s2.FPSatelliteContracts, ref lastSat, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.ExplorationContract", s2.FPExplorationContracts, ref lastExplore, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.CometSampleContract", s2.FPCometGo, ref lastComet, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.SurveyContract", s2.FPSurveyContracts, ref lastSurvey, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.StationContract", s2.FPStationContracts, ref lastStation, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.BaseContract", s2.FPBaseContracts, ref lastBase, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.ISRUContract", s2.FPISRUContracts, ref lastIsru, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "FinePrint.Contracts.TourismContract", s2.FPTouricsmContracts, ref lastTourism, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "Contracts.Templates.GrandTour", s2.FPGrandTourContracts, ref lastGrandTour, migrateLegacy, !isNewGameContext);

            ApplyLegacyFlag(s2, "MissionControllerEC.MCEContracts.MCE_Satellite_Contracts", s1.SatelliteContracts, ref lastMceSat, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "MissionControllerEC.MCEContracts.MCE_orbital_Scan_Contract", s1.OrbitalScienceContracts, ref lastMceOrbSci, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "MissionControllerEC.MCEContracts.MCE_Lander_Research_Scan", s1.GroundScienceContracts, ref lastMceGroundSci, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "MissionControllerEC.MCEContracts.EarlyContracts", s1.EarlyMCEContracts, ref lastMceEarly, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "MissionControllerEC.MCEContracts.MCE_Constellation_Contract", s1.ConstellationContracts, ref lastMceConstellation, migrateLegacy, !isNewGameContext);
            ApplyLegacyFlag(s2, "MissionControllerEC.MCEContracts.MCE_DebrisSalvage_Contract", s1.DebrisSalvageContracts, ref lastMceDebrisSalvage, migrateLegacy, !isNewGameContext);

            bool repairChanged = !isNewGameContext && s1.RepairContracts != lastMceRepair;
            if ((migrateLegacy && !s1.RepairContracts) || repairChanged)
            {
                SetTypeFlag(s2, "MissionControllerEC.MCEContracts.MCE_Repair_Goal", s1.RepairContracts);
                SetTypeFlag(s2, "MissionControllerEC.MCEContracts.MCE_Repair_Station", s1.RepairContracts);
            }
            lastMceRepair = s1.RepairContracts;

            bool roverChanged = !isNewGameContext && s1.MCERoverContracts != lastMceRover;
            if ((migrateLegacy && !s1.MCERoverContracts) || roverChanged)
            {
                SetTypeFlag(s2, "MissionControllerEC.MCEContracts.MCE_Rover_Contracts", s1.MCERoverContracts);
                SetTypeFlag(s2, "MissionControllerEC.MCEContracts.RoverContractsDrive", s1.MCERoverContracts);
            }
            lastMceRover = s1.MCERoverContracts;

            cachedGame = HighLogic.CurrentGame;
            lastInitialized = true;
            SyncToLegacySettings();
        }

        private static void ApplyLegacyFlag(
            MCE_IntergratedSettings2 s2,
            string fullName,
            bool currentValue,
            ref bool cachedValue,
            bool migrateLegacy,
            bool detectChanges)
        {
            if ((migrateLegacy && !currentValue) || (detectChanges && currentValue != cachedValue))
                SetTypeFlag(s2, fullName, currentValue);

            cachedValue = currentValue;
        }

        private static void SetTypeFlag(MCE_IntergratedSettings2 s2, string fullName, bool enabled)
        {
            if (enabled)
                s2.DisabledContractTypes.Remove(fullName);
            else
                s2.DisabledContractTypes.Add(fullName);
        }

        private static void SyncToLegacySettings()
        {
            MCE_IntergratedSettings s1 = GetSettings1();
            MCE_IntergratedSettings2 s2 = GetSettings2();
            if (s1 == null || s2 == null)
                return;

            s2.RescueKerbalContracts = !s2.DisabledContractTypes.Contains("Contracts.Templates.RecoverAsset");
            s2.PartTestContracts = !s2.DisabledContractTypes.Contains("Contracts.Templates.PartTest");
            s2.FPSatelliteContracts = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.SatelliteContract");
            s2.FPExplorationContracts = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.ExplorationContract");
            s2.FPCometGo = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.CometSampleContract");
            s2.FPSurveyContracts = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.SurveyContract");
            s2.FPStationContracts = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.StationContract");
            s2.FPBaseContracts = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.BaseContract");
            s2.FPISRUContracts = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.ISRUContract");
            s2.FPTouricsmContracts = !s2.DisabledContractTypes.Contains("FinePrint.Contracts.TourismContract");
            s2.FPGrandTourContracts = !s2.DisabledContractTypes.Contains("Contracts.Templates.GrandTour");

            s1.SatelliteContracts = !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_Satellite_Contracts");
            s1.OrbitalScienceContracts = !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_orbital_Scan_Contract");
            s1.GroundScienceContracts = !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_Lander_Research_Scan");
            s1.EarlyMCEContracts = !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.EarlyContracts");
            s1.ConstellationContracts = !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_Constellation_Contract");
            s1.DebrisSalvageContracts = !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_DebrisSalvage_Contract");

            s1.RepairContracts =
                !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_Repair_Goal") ||
                !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_Repair_Station");

            s1.MCERoverContracts =
                !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.MCE_Rover_Contracts") ||
                !s2.DisabledContractTypes.Contains("MissionControllerEC.MCEContracts.RoverContractsDrive");

            lastRescue = s2.RescueKerbalContracts;
            lastPartTest = s2.PartTestContracts;
            lastSat = s2.FPSatelliteContracts;
            lastExplore = s2.FPExplorationContracts;
            lastComet = s2.FPCometGo;
            lastSurvey = s2.FPSurveyContracts;
            lastStation = s2.FPStationContracts;
            lastBase = s2.FPBaseContracts;
            lastIsru = s2.FPISRUContracts;
            lastTourism = s2.FPTouricsmContracts;
            lastGrandTour = s2.FPGrandTourContracts;
            lastMceSat = s1.SatelliteContracts;
            lastMceOrbSci = s1.OrbitalScienceContracts;
            lastMceGroundSci = s1.GroundScienceContracts;
            lastMceEarly = s1.EarlyMCEContracts;
            lastMceRepair = s1.RepairContracts;
            lastMceRover = s1.MCERoverContracts;
            lastMceConstellation = s1.ConstellationContracts;
            lastMceDebrisSalvage = s1.DebrisSalvageContracts;
        }

        internal static void ApplyFilters()
        {
            EnsureInitialized();
            if (ContractSystem.ContractTypes == null)
                return;

            MCE_IntergratedSettings2 s2 = GetSettings2();
            if (s2 == null)
                return;

            int removed = 0;
            int restored = 0;

            // Keep abstract base classes (e.g., CustomContractBase) out of ContractSystem's type list,
            // while keeping all concrete Custom Contract classes registered so KSP can deserialize Active
            // and Offered custom contracts across scene switches (VAB/SPH/Flight/Reload).
            for (int i = ContractSystem.ContractTypes.Count - 1; i >= 0; i--)
            {
                Type t = ContractSystem.ContractTypes[i];
                if (t != null && t.IsAbstract)
                {
                    ContractSystem.ContractTypes.RemoveAt(i);
                    removed++;
                }
            }

            IReadOnlyList<CustomContractDefinition> customDefs = CustomContractRegistry.Definitions;
            for (int i = 0; i < customDefs.Count; i++)
            {
                Type ct = customDefs[i].ContractType;
                if (ct != null && !ct.IsAbstract && !ContractSystem.ContractTypes.Contains(ct))
                {
                    ContractSystem.ContractTypes.Add(ct);
                    restored++;
                }
            }

            foreach (Type t in InitialContractSystemSnapshot)
            {
                if (t == null || t.IsAbstract)
                    continue;

                if (CustomContractRegistry.IsCustomContractType(t))
                {
                    if (!ContractSystem.ContractTypes.Contains(t))
                    {
                        ContractSystem.ContractTypes.Add(t);
                        restored++;
                    }
                    continue;
                }

                bool disabled = s2.DisabledContractTypes.Contains(t.FullName ?? t.Name);
                bool currentlyPresent = ContractSystem.ContractTypes.Contains(t);

                if (disabled && currentlyPresent)
                {
                    // Do not strip a filtered type if an Active/Offered contract of that type already exists
                    // in the current save, otherwise KSP will fail to reload it on scene change.
                    if (!HasExistingContractOfType(t))
                    {
                        ContractSystem.ContractTypes.Remove(t);
                        removed++;
                    }
                }
                else if (!disabled && !currentlyPresent)
                {
                    ContractSystem.ContractTypes.Add(t);
                    restored++;
                }
            }

            if (removed > 0 || restored > 0)
            {
                Log.Info(string.Format(
                    "ContractFilterManager applied filters: {0} removed, {1} restored, {2} total disabled.",
                    removed, restored, s2.DisabledContractTypes.Count));
            }
        }

        private static bool HasExistingContractOfType(Type contractType)
        {
            if (contractType == null || ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
                return false;

            for (int i = 0; i < ContractSystem.Instance.Contracts.Count; i++)
            {
                Contract c = ContractSystem.Instance.Contracts[i];
                if (c != null && c.GetType() == contractType &&
                    (c.ContractState == Contract.State.Active || c.ContractState == Contract.State.Offered))
                {
                    return true;
                }
            }
            return false;
        }

        internal static int ClearDisabledOfferedContracts()
        {
            if (ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
                return 0;

            List<Contract> offered = ContractSystem.Instance.Contracts
                .Where(c => c != null && c.ContractState == Contract.State.Offered && !IsContractEnabled(c.GetType()))
                .ToList();

            foreach (Contract c in offered)
            {
                c.Withdraw();
            }

            // MC3-REVIEW: Re-apply filters after withdrawing offered contracts so disabled types are immediately removed from ContractSystem.ContractTypes.
            // Bug Fix & Lesson: Found during playtesting that withdrawing disabled contracts wasn't enough—KSP's ContractSystem
            // kept regenerating them until ApplyFilters() pruned their types from ContractTypes right after withdrawal.
            ApplyFilters();
            return offered.Count;
        }
    }
}
