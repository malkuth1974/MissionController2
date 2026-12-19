using System;
using System.Collections.Generic;

namespace MissionControllerEC
{
    /// <summary>
    /// Discovers mineable and storable cargo resources from KSP's loaded PartResourceLibrary
    /// and ResourceMap (supporting stock Ore plus modded CRP, Snacks!, USI, and TAC-LS resources),
    /// while filtering out non-cargo utilities like ElectricCharge, IntakeAir, SolidFuel, and Ablator.
    /// </summary>
    public static class MC3ResourceCatalog
    {
        /// <summary>
        /// Summary of a cargo-eligible resource discovered in the current game install.
        /// </summary>
        public sealed class ResourceInfo
        {
            public string Name;
            public string DisplayName;
            public float Density;
            public float UnitCost;
            public bool IsMineable;
        }

        private static readonly HashSet<string> ExcludedResourceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ElectricCharge",
            "IntakeAir",
            "IntakeAtm",
            "SolidFuel",
            "Ablator",
            "EVA Propellant",
            "CoreHeat",
            "ThermalPower",
            "Megajoules",
            "StoredCharge",
            "WasteHeat"
        };

        /// <summary>
        /// Pure filter rule determining whether a resource definition belongs in cargo/mining lists.
        /// </summary>
        public static bool IsEligibleCargoResource(
            string resourceName,
            float density,
            bool isVisible,
            ResourceTransferMode transferMode,
            bool isMineable)
        {
            if (string.IsNullOrEmpty(resourceName) || string.IsNullOrEmpty(resourceName.Trim()))
                return false;

            if (ExcludedResourceNames.Contains(resourceName.Trim()))
                return false;

            if (isMineable)
                return true;

            return isVisible && density > 0f && transferMode != ResourceTransferMode.NONE;
        }

        /// <summary>
        /// Returns all cargo/mineable resources available in the current KSP installation,
        /// with Ore sorted first and remaining resources ordered alphabetically by display name.
        /// </summary>
        public static List<ResourceInfo> GetCargoResources()
        {
            List<ResourceInfo> results = new List<ResourceInfo>();
            if (PartResourceLibrary.Instance == null || PartResourceLibrary.Instance.resourceDefinitions == null)
                return results;

            HashSet<string> mineableSet = CollectAllMineableResourceNames();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (PartResourceDefinition def in PartResourceLibrary.Instance.resourceDefinitions)
            {
                if (def == null || string.IsNullOrEmpty(def.name) || !seen.Add(def.name))
                    continue;

                bool isMineable = mineableSet.Contains(def.name);
                if (!IsEligibleCargoResource(def.name, def.density, def.isVisible, def.resourceTransferMode, isMineable))
                    continue;

                string display = string.IsNullOrEmpty(def.displayName) ? def.name : def.displayName;
                results.Add(new ResourceInfo
                {
                    Name = def.name,
                    DisplayName = display,
                    Density = def.density,
                    UnitCost = def.unitCost,
                    IsMineable = isMineable
                });
            }

            results.Sort((a, b) =>
            {
                bool aOre = string.Equals(a.Name, "Ore", StringComparison.OrdinalIgnoreCase);
                bool bOre = string.Equals(b.Name, "Ore", StringComparison.OrdinalIgnoreCase);
                if (aOre != bOre)
                    return aOre ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            return results;
        }

        /// <summary>
        /// Lists mineable resource names for a specific body (or globally when body is null),
        /// filtered through the same non-cargo exclusion rules.
        /// </summary>
        public static List<string> GetMineableResourceNames(CelestialBody body = null, HarvestTypes harvestType = HarvestTypes.Planetary)
        {
            List<string> names = new List<string>();
            if (ResourceMap.Instance == null)
                return names;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (body != null)
            {
                List<PlanetaryResource> items = ResourceMap.Instance.GetResourceItemList(harvestType, body);
                if (items != null)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        PlanetaryResource item = items[i];
                        if (item == null || string.IsNullOrEmpty(item.resourceName))
                            continue;
                        if (!ExcludedResourceNames.Contains(item.resourceName) && seen.Add(item.resourceName))
                            names.Add(item.resourceName);
                    }
                }
            }
            else
            {
                List<string> fetched = ResourceMap.Instance.FetchAllResourceNames(harvestType);
                if (fetched != null)
                {
                    for (int i = 0; i < fetched.Count; i++)
                    {
                        string resName = fetched[i];
                        if (string.IsNullOrEmpty(resName))
                            continue;
                        if (!ExcludedResourceNames.Contains(resName) && seen.Add(resName))
                            names.Add(resName);
                    }
                }
            }

            names.Sort((a, b) =>
            {
                bool aOre = string.Equals(a, "Ore", StringComparison.OrdinalIgnoreCase);
                bool bOre = string.Equals(b, "Ore", StringComparison.OrdinalIgnoreCase);
                if (aOre != bOre)
                    return aOre ? -1 : 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });
            return names;
        }

        private static HashSet<string> CollectAllMineableResourceNames()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ResourceMap.Instance == null)
                return set;

            HarvestTypes[] harvestTypes =
            {
                HarvestTypes.Planetary,
                HarvestTypes.Oceanic,
                HarvestTypes.Atmospheric,
                HarvestTypes.Exospheric
            };

            for (int h = 0; h < harvestTypes.Length; h++)
            {
                List<string> list = ResourceMap.Instance.FetchAllResourceNames(harvestTypes[h]);
                if (list == null)
                    continue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (!string.IsNullOrEmpty(list[i]))
                        set.Add(list[i]);
                }
            }

            return set;
        }
    }
}
