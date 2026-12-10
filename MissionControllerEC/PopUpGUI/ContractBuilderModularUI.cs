using System;
using System.Collections.Generic;
using MissionControllerEC.MCEContracts;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Modular Custom Mission builder UI helpers for <see cref="ContractBuilderWindow"/>:
    /// filter bar, collapsible objective cards, preset management, and challenge modifiers.
    /// </summary>
    internal partial class ContractBuilderWindow
    {
        private enum ModularModuleFilter
        {
            All = 0,
            Enabled = 1,
            Core = 2,
            AddOns = 3
        }

        private ModularModuleFilter modularFilter = ModularModuleFilter.All;
        private readonly Dictionary<string, bool> modularExpandedState = new Dictionary<string, bool>(StringComparer.Ordinal);

        private bool IsModularCardExpanded(string key)
        {
            bool expanded;
            return modularExpandedState.TryGetValue(key, out expanded) ? expanded : true;
        }

        private void SetModularCardExpanded(string key, bool expanded)
        {
            modularExpandedState[key] = expanded;
        }

        /// <summary>
        /// Renders the Modular Custom Mission configuration view: presets, destination/mode,
        /// filterable collapsible objective cards (Core + Add-Ons), modifiers, and title/description.
        /// </summary>
        internal void DrawModularMissionFields()
        {
            SaveInfo.EnsureModularMissionDefaults();
            CelestialBody body = Tools.GetSafeBody(SaveInfo.ModularMissionBodyIDX);
            if (modularPresets == null)
                modularPresets = ModularMissionPresetStore.LoadAll();

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    showModularGuide ? "Modular Custom Mission \u2014 Player Guide" : "Build a custom 1\u20134 objective contract on one screen.",
                    smallMutedStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(showModularGuide ? "<- Back to Builder" : "How It Works / Guide...", BtnStyle, GUILayout.Width(164f), GUILayout.Height(22f)))
                {
                    showModularGuide = !showModularGuide;
                    bodyScrollPos = Vector2.zero;
                }
            }
            GUILayout.Space(3f);

            if (showModularGuide)
            {
                DrawModularMissionGuide();
                return;
            }

            DrawModularPresetsCard();
            DrawModularDestinationCard(body);
            DrawModularObjectivesCard(body);
            DrawModularModifiersCard();

            DrawTitleDescSection(
                ref SaveInfo.ModularMissionName,
                ref SaveInfo.ModularMissionDesc);
        }

        // Compact 2-row preset bar for saving, cycling, loading, and deleting user presets.
        private void DrawModularPresetsCard()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Saved Presets", sectionTitleStyle, GUILayout.Width(105f));
                    GUILayout.Label("Name:", mutedLabelStyle, GUILayout.Width(46f));
                    modularPresetName = GUILayout.TextField(modularPresetName ?? string.Empty, 40, FieldStyle, GUILayout.Width(180f));
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Save", BtnStyle, GUILayout.Width(58f), GUILayout.Height(22f)))
                    {
                        ModularMissionPresetStore.SaveCurrent(modularPresetName);
                        modularPresets = ModularMissionPresetStore.LoadAll();
                        modularPresetIdx = Math.Max(0, modularPresets.FindIndex(p =>
                            string.Equals(p.Name, (modularPresetName ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)));
                        modularPresetStatus = "Saved preset '" + (modularPresetName ?? string.Empty).Trim() + "'.";
                    }

                    if (modularPresets.Count > 0)
                    {
                        modularPresetIdx = Mathf.Clamp(modularPresetIdx, 0, modularPresets.Count - 1);
                        GUILayout.Space(12f);
                        if (GUILayout.Button("<", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                            modularPresetIdx = (modularPresetIdx - 1 + modularPresets.Count) % modularPresets.Count;
                        GUILayout.Label(modularPresets[modularPresetIdx].Name, valueLabelStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button(">", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                            modularPresetIdx = (modularPresetIdx + 1) % modularPresets.Count;
                        GUILayout.Space(4f);
                        if (GUILayout.Button("Load", BtnStyle, GUILayout.Width(54f), GUILayout.Height(22f)))
                        {
                            ModularMissionPresetStore.Apply(modularPresets[modularPresetIdx]);
                            SyncNumericTextFields();
                            modularPresetStatus = "Loaded preset '" + modularPresets[modularPresetIdx].Name + "'.";
                        }
                        GUILayout.Space(3f);
                        if (GUILayout.Button("Del", BtnStyle, GUILayout.Width(42f), GUILayout.Height(22f)))
                        {
                            string delName = modularPresets[modularPresetIdx].Name;
                            ModularMissionPresetStore.Delete(delName);
                            modularPresets = ModularMissionPresetStore.LoadAll();
                            modularPresetIdx = 0;
                            modularPresetStatus = "Deleted preset '" + delName + "'.";
                        }
                    }
                    else
                    {
                        GUILayout.FlexibleSpace();
                    }
                }

                if (!string.IsNullOrEmpty(modularPresetStatus))
                    GUILayout.Label(modularPresetStatus, smallMutedStyle);
            }
        }

        // 2-column Destination & Mission Mode card matching the standard template tabs.
        private void DrawModularDestinationCard(CelestialBody body)
        {
            using (new GUILayout.HorizontalScope())
            {
                using (new GUILayout.VerticalScope(boxStyle, GUILayout.Width(425f)))
                {
                    GUILayout.Label("Destination Body", sectionTitleStyle);
                    DrawBodySelectorCard(
                        body,
                        SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit,
                        SaveInfo.ModularAltMeters,
                        SaveInfo.ModularIncDeg,
                        idx =>
                        {
                            SaveInfo.ModularMissionBodyIDX = idx;
                            SaveInfo.EnsureModularMissionDefaults();
                            SyncNumericTextFields();
                        },
                        () => BodySelection.StartBodySelection(() =>
                        {
                            SaveInfo.EnsureModularMissionDefaults();
                            SyncNumericTextFields();
                        }, modularMission: true));
                }

                GUILayout.Space(6f);

                using (new GUILayout.VerticalScope(boxStyle, GUILayout.ExpandWidth(true)))
                {
                    GUILayout.Label("Flight Profile & Orbit Target", sectionTitleStyle);
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Flyby", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby ? activeToggleBtnStyle : BtnStyle, GUILayout.Height(24f)))
                        {
                            SaveInfo.ModularMode = SaveInfo.ModularMissionMode.Flyby;
                            SaveInfo.ModularUseOrbitHold = false;
                            if (SaveInfo.ModularScience != SaveInfo.ModularScienceType.StockScience)
                                SaveInfo.ModularScience = SaveInfo.ModularScienceType.None;
                            SaveInfo.ModularPlantFlag = false;
                            SaveInfo.ModularUseDocking = false;
                            SaveInfo.ModularTightOrbit = false;
                        }
                        if (GUILayout.Button("Orbit", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit ? activeToggleBtnStyle : BtnStyle, GUILayout.Height(24f)))
                        {
                            SaveInfo.ModularMode = SaveInfo.ModularMissionMode.Orbit;
                            SaveInfo.ModularPlantFlag = false;
                            if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec ||
                                SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample)
                                SaveInfo.ModularScience = SaveInfo.ModularScienceType.None;
                        }
                        if (GUILayout.Button("Landing", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Landing ? activeToggleBtnStyle : BtnStyle, GUILayout.Height(24f)))
                        {
                            SaveInfo.ModularMode = SaveInfo.ModularMissionMode.Landing;
                            SaveInfo.ModularTightOrbit = false;
                            if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample)
                                SaveInfo.ModularScience = SaveInfo.ModularScienceType.None;
                        }
                        if (GUILayout.Button("Land + Return", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn ? activeToggleBtnStyle : BtnStyle, GUILayout.Height(24f)))
                        {
                            SaveInfo.ModularMode = SaveInfo.ModularMissionMode.LandingAndReturn;
                            SaveInfo.ModularReturnHome = false;
                            SaveInfo.ModularTightOrbit = false;
                        }
                    }

                    if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit || SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby)
                    {
                        GUILayout.Space(6f);
                        using (new GUILayout.HorizontalScope())
                        {
                            string altLabel = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby ? "Max Flyby (m):" : "Orbit Alt (m):";
                            GUILayout.Label(altLabel, mutedLabelStyle, GUILayout.Width(96f));
                            modularAltInput = GUILayout.TextField(modularAltInput ?? string.Empty, 12, FieldStyle, GUILayout.Width(104f));
                            if (double.TryParse(modularAltInput, out double parsedAlt) && parsedAlt > 1000.0)
                                SaveInfo.ModularAltMeters = parsedAlt;
                            GUILayout.FlexibleSpace();
                        }

                        if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit)
                        {
                            GUILayout.Space(4f);
                            using (new GUILayout.HorizontalScope())
                            {
                                GUILayout.Label(string.Format("Inclination: {0:0}\u00b0", SaveInfo.ModularIncDeg), mutedLabelStyle, GUILayout.Width(104f));
                                SaveInfo.ModularIncDeg = Math.Round(GUILayout.HorizontalSlider((float)SaveInfo.ModularIncDeg, 0f, 90f));
                            }
                        }
                    }
                    else
                    {
                        GUILayout.Space(8f);
                        GUILayout.Label(
                            SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn
                                ? "Touch down on target surface and recover crew/samples safely back on Kerbin."
                                : "Touch down safely on the target body surface (add Return Home below if needed).",
                            smallMutedStyle);
                    }
                }
            }
        }

        // Filterable, collapsible objective cards covering all 10 Core modules and any registered Add-On modules.
        private void DrawModularObjectivesCard(CelestialBody body)
        {
            int objCount = SaveInfo.GetModularObjectiveCount();
            bool isFlyby = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby;
            bool isOrbitMode = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit;
            bool canAddMore = objCount < 4;

            IReadOnlyList<MC3ModularModule> extModules = MC3Api.GetRegisteredModularModules();
            int availableExtCount = 0;
            for (int i = 0; i < extModules.Count; i++)
            {
                if (MC3Api.SafeIsAvailable(extModules[i], body, SaveInfo.ModularMode))
                    availableExtCount++;
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                // Compact filter pill bar above the module list + right-aligned objective counter.
                GUILayout.Space(2f);
                DrawModularFilterBar(objCount, availableExtCount);
                GUILayout.Space(6f);

                int renderedCount = 0;

                if (modularFilter != ModularModuleFilter.AddOns)
                {
                    GUILayout.Label("Core Objectives", goldHeaderStyle);
                    GUILayout.Space(2f);
                    // 1. Orbit Hold Timer
                    if (ShouldShowModule(SaveInfo.ModularUseOrbitHold, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:orbithold",
                            "Orbit Hold Timer",
                            isFlyby ? "Unavailable in Flyby mode." : "Maintain target orbit for 6h to 3d.",
                            SaveInfo.ModularUseOrbitHold,
                            !isFlyby && (SaveInfo.ModularUseOrbitHold || canAddMore),
                            hasConfigUI: true,
                            next => SaveInfo.ModularUseOrbitHold = next,
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    GUILayout.Label("Hold Time:", smallMutedStyle, GUILayout.Width(74f));
                                    DrawModularDurationBtn("6h", 21600.0, ref SaveInfo.ModularOrbitHoldSeconds);
                                    DrawModularDurationBtn("12h", 43200.0, ref SaveInfo.ModularOrbitHoldSeconds);
                                    DrawModularDurationBtn("24h", 86400.0, ref SaveInfo.ModularOrbitHoldSeconds);
                                    DrawModularDurationBtn("3d", 259200.0, ref SaveInfo.ModularOrbitHoldSeconds);
                                }
                            });
                    }

                    // 2. Satellite Spec & Frequency Lock
                    if (ShouldShowModule(SaveInfo.ModularUseSatSpec, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:satspec",
                            "Satellite Spec & Frequency Lock",
                            "Require a specific satellite role and radio frequency.",
                            SaveInfo.ModularUseSatSpec,
                            SaveInfo.ModularUseSatSpec || canAddMore,
                            hasConfigUI: true,
                            next => SaveInfo.ModularUseSatSpec = next,
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    string[] satTypes = { "Communication", "Navigation", "Weather", "Research" };
                                    for (int i = 0; i < satTypes.Length; i++)
                                    {
                                        string st = satTypes[i];
                                        if (GUILayout.Button(st, SaveInfo.ModularSatType == st ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(120f), GUILayout.Height(22f)))
                                            SaveInfo.ModularSatType = st;
                                        GUILayout.Space(3f);
                                    }
                                    GUILayout.FlexibleSpace();
                                }
                                GUILayout.Space(2f);
                                using (new GUILayout.HorizontalScope())
                                {
                                    GUILayout.Label(string.Format("Frequency: {0:0.0} MHz", SaveInfo.ModularSatFreq), smallMutedStyle, GUILayout.Width(130f));
                                    if (GUILayout.Button("-10", BtnStyle, GUILayout.Width(42f), GUILayout.Height(22f))) SaveInfo.ModularSatFreq = Math.Max(10f, SaveInfo.ModularSatFreq - 10f);
                                    if (GUILayout.Button("+10", BtnStyle, GUILayout.Width(42f), GUILayout.Height(22f))) SaveInfo.ModularSatFreq = Math.Min(990f, SaveInfo.ModularSatFreq + 10f);
                                    GUILayout.FlexibleSpace();
                                }
                            });
                    }

                    // 3. Science Scan / Sample
                    bool sciActive = SaveInfo.ModularScience != SaveInfo.ModularScienceType.None;
                    if (ShouldShowModule(sciActive, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:science",
                            "Science Experiment or Sample",
                            "Collect stock science, run an orbital/surface scan, or return a sample.",
                            sciActive,
                            sciActive || canAddMore,
                            hasConfigUI: true,
                            next => SaveInfo.ModularScience = next ? SaveInfo.ModularScienceType.StockScience : SaveInfo.ModularScienceType.None,
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    if (GUILayout.Button("Stock Science", SaveInfo.ModularScience == SaveInfo.ModularScienceType.StockScience ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(150f), GUILayout.Height(22f)))
                                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.StockScience;
                                    GUILayout.Space(4f);
                                    GUI.enabled = !isFlyby;
                                    if (GUILayout.Button("Orbital Ionization", SaveInfo.ModularScience == SaveInfo.ModularScienceType.OrbitalIonization ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(155f), GUILayout.Height(22f)))
                                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.OrbitalIonization;
                                    GUI.enabled = true;
                                    GUILayout.Space(4f);
                                    GUI.enabled = !isFlyby && !isOrbitMode;
                                    if (GUILayout.Button("Surface Mass Spec", SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(160f), GUILayout.Height(22f)))
                                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.LanderMassSpec;
                                    GUILayout.Space(4f);
                                    GUI.enabled = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn && (body == null || !body.isHomeWorld);
                                    if (GUILayout.Button("Sample Return", SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(140f), GUILayout.Height(22f)))
                                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.SurfaceSample;
                                    GUI.enabled = true;
                                    GUILayout.FlexibleSpace();
                                }

                                if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.OrbitalIonization ||
                                    SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec)
                                {
                                    GUILayout.Space(3f);
                                    using (new GUILayout.HorizontalScope())
                                    {
                                        GUILayout.Label("Scan Time:", smallMutedStyle, GUILayout.Width(74f));
                                        DrawModularDurationBtn("30m", 1800.0, ref SaveInfo.ModularScienceSeconds);
                                        DrawModularDurationBtn("1h", 3600.0, ref SaveInfo.ModularScienceSeconds);
                                        DrawModularDurationBtn("3h", 10800.0, ref SaveInfo.ModularScienceSeconds);
                                    }
                                }
                            });
                    }

                    // 4. Crew / Uncrewed Probe Requirement
                    bool crewActive = SaveInfo.ModularCrew != SaveInfo.ModularCrewMode.Any;
                    if (ShouldShowModule(crewActive, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:crew",
                            "Crew or Uncrewed Probe",
                            "Require a specific crew count or an uncrewed probe.",
                            crewActive,
                            crewActive || canAddMore,
                            hasConfigUI: true,
                            next => SaveInfo.ModularCrew = next ? SaveInfo.ModularCrewMode.Crewed : SaveInfo.ModularCrewMode.Any,
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    bool isUncrewed = SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.UncrewedProbe;
                                    bool isCrewed = SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Crewed;
                                    if (GUILayout.Button("Crewed Vessel", isCrewed ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(140f), GUILayout.Height(22f)))
                                        SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.Crewed;
                                    GUILayout.Space(4f);
                                    if (GUILayout.Button("Uncrewed Probe", isUncrewed ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(140f), GUILayout.Height(22f)))
                                    {
                                        SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.UncrewedProbe;
                                        SaveInfo.ModularUseTourists = false;
                                        SaveInfo.ModularPlantFlag = false;
                                    }
                                    GUILayout.FlexibleSpace();
                                }
                                if (SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Crewed)
                                {
                                    GUILayout.Space(2f);
                                    using (new GUILayout.HorizontalScope())
                                    {
                                        GUILayout.Label("Crew Count:", smallMutedStyle, GUILayout.Width(90f));
                                        if (GUILayout.Button("-", BtnStyle, GUILayout.Width(30f), GUILayout.Height(22f)))
                                            SaveInfo.ModularCrewCount = Math.Max(1, SaveInfo.ModularCrewCount - 1);
                                        GUILayout.Label(SaveInfo.ModularCrewCount.ToString(), valueLabelStyle, GUILayout.Width(28f));
                                        if (GUILayout.Button("+", BtnStyle, GUILayout.Width(30f), GUILayout.Height(22f)))
                                            SaveInfo.ModularCrewCount = Math.Min(6, SaveInfo.ModularCrewCount + 1);
                                        GUILayout.FlexibleSpace();
                                    }
                                }
                            });
                    }

                    // 5. Tourist Passengers
                    if (ShouldShowModule(SaveInfo.ModularUseTourists, isCore: true))
                    {
                        renderedCount++;
                        bool isUncrewed = SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.UncrewedProbe;
                        DrawModularObjectiveCard(
                            "core:tourists",
                            "Tourist Passengers",
                            isUncrewed ? "Disabled while Uncrewed Probe is active." : "Carry 1–6 paying tourists along for the mission.",
                            SaveInfo.ModularUseTourists,
                            SaveInfo.ModularUseTourists || canAddMore,
                            hasConfigUI: true,
                            next =>
                            {
                                if (next && SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.UncrewedProbe)
                                    SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.Any;
                                SaveInfo.ModularUseTourists = next;
                            },
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    GUILayout.Label("Tourist Count:", smallMutedStyle, GUILayout.Width(96f));
                                    if (GUILayout.Button("-", BtnStyle, GUILayout.Width(30f), GUILayout.Height(22f)))
                                        SaveInfo.ModularTouristCount = Math.Max(1, SaveInfo.ModularTouristCount - 1);
                                    GUILayout.Label(SaveInfo.ModularTouristCount.ToString(), valueLabelStyle, GUILayout.Width(28f));
                                    if (GUILayout.Button("+", BtnStyle, GUILayout.Width(30f), GUILayout.Height(22f)))
                                        SaveInfo.ModularTouristCount = Math.Min(6, SaveInfo.ModularTouristCount + 1);
                                    GUILayout.FlexibleSpace();
                                }
                            });
                    }

                    // 6. Plant a Flag (Stock)
                    bool canPlantFlag = (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Landing ||
                                         SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn) &&
                                        SaveInfo.ModularCrew != SaveInfo.ModularCrewMode.UncrewedProbe &&
                                        (body == null || !body.isHomeWorld);
                    if (ShouldShowModule(SaveInfo.ModularPlantFlag, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:flag",
                            "Plant a Flag (Stock)",
                            canPlantFlag ? "Plant a flag on the target surface." : "Requires crewed Landing on a non-home body.",
                            SaveInfo.ModularPlantFlag,
                            canPlantFlag && (SaveInfo.ModularPlantFlag || canAddMore),
                            hasConfigUI: false,
                            next => SaveInfo.ModularPlantFlag = next,
                            null);
                    }

                    // 7. Return Home
                    bool canReturnHome = SaveInfo.ModularMode != SaveInfo.ModularMissionMode.LandingAndReturn &&
                                         (body == null || !body.isHomeWorld);
                    if (!canReturnHome && SaveInfo.ModularReturnHome)
                        SaveInfo.ModularReturnHome = false;
                    if (ShouldShowModule(SaveInfo.ModularReturnHome, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:return",
                            "Return Home (Kerbin)",
                            canReturnHome ? "Land and recover vessel safely on Kerbin." : "Already included or on home body.",
                            SaveInfo.ModularReturnHome,
                            canReturnHome && (SaveInfo.ModularReturnHome || canAddMore),
                            hasConfigUI: false,
                            next => SaveInfo.ModularReturnHome = next,
                            null);
                    }

                    // 8. Orbital Docking
                    bool dockingUnlocked = SaveInfo.IsDockingPortUnlocked();
                    if (!dockingUnlocked && SaveInfo.ModularUseDocking)
                        SaveInfo.ModularUseDocking = false;
                    if (ShouldShowModule(SaveInfo.ModularUseDocking, isCore: true))
                    {
                        renderedCount++;
                        string dockSub = !dockingUnlocked
                            ? "Locked: Research a Docking Port in R&D first."
                            : (isFlyby ? "Unavailable in Flyby mode." : "Dock with an existing station/base or 2-launch rendezvous.");
                        DrawModularObjectiveCard(
                            "core:docking",
                            "Orbital Docking",
                            dockSub,
                            SaveInfo.ModularUseDocking,
                            dockingUnlocked && !isFlyby && (SaveInfo.ModularUseDocking || canAddMore),
                            hasConfigUI: true,
                            next => SaveInfo.ModularUseDocking = next,
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    if (GUILayout.Button("Existing Target", !SaveInfo.ModularDockTwoLaunch ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(145f), GUILayout.Height(22f)))
                                        SaveInfo.ModularDockTwoLaunch = false;
                                    GUILayout.Space(4f);
                                    if (GUILayout.Button("2-Launch Rendezvous", SaveInfo.ModularDockTwoLaunch ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(175f), GUILayout.Height(22f)))
                                        SaveInfo.ModularDockTwoLaunch = true;
                                    GUILayout.FlexibleSpace();
                                }

                                GUILayout.Space(2f);
                                if (!SaveInfo.ModularDockTwoLaunch)
                                {
                                    using (new GUILayout.HorizontalScope())
                                    {
                                        if (vessels.Count == 0)
                                        {
                                            SaveInfo.ModularDockVesselId = string.Empty;
                                            SaveInfo.ModularDockVesselName = "None Loaded";
                                            GUILayout.Label("No Stations or Bases in flight (use 2-Launch Rendezvous).", warningStyle);
                                        }
                                        else
                                        {
                                            modularDockVesselIdx = Mathf.Clamp(modularDockVesselIdx, 0, vessels.Count - 1);
                                            if (GUILayout.Button("<", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                                modularDockVesselIdx = (modularDockVesselIdx - 1 + vessels.Count) % vessels.Count;
                                            GUILayout.Space(6f);
                                            SupplyVesselList dockTarget = vessels[modularDockVesselIdx];
                                            SaveInfo.ModularDockVesselId = dockTarget.vesselId;
                                            SaveInfo.ModularDockVesselName = dockTarget.vesselName;
                                            string bName = dockTarget.body != null ? dockTarget.body.bodyName : "?";
                                            GUILayout.Label(string.Format("{0} ({1})", dockTarget.vesselName, bName), valueLabelStyle);
                                            GUILayout.FlexibleSpace();
                                            if (GUILayout.Button(">", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                                modularDockVesselIdx = (modularDockVesselIdx + 1) % vessels.Count;
                                        }
                                    }
                                }
                                else
                                {
                                    GUILayout.Label("Launch 2 separate vessels after accepting and dock in target orbit.", smallMutedStyle);
                                }

                                if (!SaveInfo.IsRcsUnlocked())
                                    GUILayout.Label("Tip: RCS thrusters aren't unlocked in R&D yet.", warningStyle);
                            });
                    }

                    // 9. EVA Attach Part
                    bool canEvaAttach = !isFlyby && SaveInfo.ModularCrew != SaveInfo.ModularCrewMode.UncrewedProbe;
                    if (!canEvaAttach && SaveInfo.ModularUseEvaAttach)
                        SaveInfo.ModularUseEvaAttach = false;
                    if (ShouldShowModule(SaveInfo.ModularUseEvaAttach, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:eva",
                            "EVA Attach Part (Stock)",
                            canEvaAttach ? "EVA a Kerbal to attach a part onto an orbiting vessel." : "Requires crewed non-Flyby mission.",
                            SaveInfo.ModularUseEvaAttach,
                            canEvaAttach && (SaveInfo.ModularUseEvaAttach || canAddMore),
                            hasConfigUI: true,
                            next =>
                            {
                                SaveInfo.ModularUseEvaAttach = next;
                                if (next && orbitingTargets.Count > 0)
                                {
                                    modularEvaVesselIdx = Mathf.Clamp(modularEvaVesselIdx, 0, orbitingTargets.Count - 1);
                                    SyncModularOrbitToTarget(orbitingTargets[modularEvaVesselIdx]);
                                }
                            },
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    if (orbitingTargets.Count == 0)
                                    {
                                        SaveInfo.ModularEvaVesselPersistentId = 0;
                                        SaveInfo.ModularEvaVesselName = "None Loaded";
                                        GUILayout.Label("No orbiting Probes/Satellites/Stations in flight.", warningStyle);
                                    }
                                    else
                                    {
                                        modularEvaVesselIdx = Mathf.Clamp(modularEvaVesselIdx, 0, orbitingTargets.Count - 1);
                                        bool vesselChanged = false;
                                        if (GUILayout.Button("<", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                        {
                                            modularEvaVesselIdx = (modularEvaVesselIdx - 1 + orbitingTargets.Count) % orbitingTargets.Count;
                                            vesselChanged = true;
                                        }
                                        GUILayout.Space(6f);
                                        OrbitingVesselTarget evaTarget = orbitingTargets[modularEvaVesselIdx];
                                        if (vesselChanged)
                                            SyncModularOrbitToTarget(evaTarget);
                                        SaveInfo.ModularEvaVesselPersistentId = evaTarget.PersistentId;
                                        SaveInfo.ModularEvaVesselName = evaTarget.Name;
                                        string ebName = evaTarget.Body != null ? evaTarget.Body.bodyName : "?";
                                        GUILayout.Label(string.Format("{0} ({1})", evaTarget.Name, ebName), valueLabelStyle);
                                        GUILayout.FlexibleSpace();
                                        if (GUILayout.Button(">", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                        {
                                            modularEvaVesselIdx = (modularEvaVesselIdx + 1) % orbitingTargets.Count;
                                            SyncModularOrbitToTarget(orbitingTargets[modularEvaVesselIdx]);
                                        }
                                    }
                                }

                                List<KeyValuePair<string, string>> evaParts = GetUnlockedEvaParts();
                                if (evaParts.Count > 0)
                                {
                                    GUILayout.Space(2f);
                                    modularEvaPartIdx = Mathf.Clamp(modularEvaPartIdx, 0, evaParts.Count - 1);
                                    using (new GUILayout.HorizontalScope())
                                    {
                                        GUILayout.Label("Part:", smallMutedStyle, GUILayout.Width(42f));
                                        if (GUILayout.Button("<", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                            modularEvaPartIdx = (modularEvaPartIdx - 1 + evaParts.Count) % evaParts.Count;
                                        GUILayout.Space(6f);
                                        SaveInfo.ModularEvaPartName = evaParts[modularEvaPartIdx].Key;
                                        GUILayout.Label(evaParts[modularEvaPartIdx].Value, valueLabelStyle);
                                        GUILayout.FlexibleSpace();
                                        if (GUILayout.Button(">", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                            modularEvaPartIdx = (modularEvaPartIdx + 1) % evaParts.Count;
                                    }
                                }
                            });
                    }

                    // 10. Constellation Phasing
                    List<OrbitingVesselTarget> phaseAnchors = GetCircularPhaseAnchors(body);
                    if (!isOrbitMode && SaveInfo.ModularUsePhase)
                        SaveInfo.ModularUsePhase = false;
                    if (ShouldShowModule(SaveInfo.ModularUsePhase, isCore: true))
                    {
                        renderedCount++;
                        string phaseSub = !isOrbitMode
                            ? "Requires Orbit mode."
                            : (phaseAnchors.Count == 0 ? "No circular anchor satellites found at target body." : "Match circular anchor orbit with 15m phase lock.");
                        DrawModularObjectiveCard(
                            "core:phase",
                            "Constellation Phasing (15m Lock)",
                            phaseSub,
                            SaveInfo.ModularUsePhase,
                            isOrbitMode && (SaveInfo.ModularUsePhase || (canAddMore && phaseAnchors.Count > 0)),
                            hasConfigUI: true,
                            next =>
                            {
                                SaveInfo.ModularUsePhase = next;
                                if (next && phaseAnchors.Count > 0)
                                {
                                    modularPhaseAnchorIdx = Mathf.Clamp(modularPhaseAnchorIdx, 0, phaseAnchors.Count - 1);
                                    SyncModularToPhaseAnchor(phaseAnchors[modularPhaseAnchorIdx]);
                                }
                            },
                            () =>
                            {
                                using (new GUILayout.HorizontalScope())
                                {
                                    if (phaseAnchors.Count == 0)
                                    {
                                        SaveInfo.ModularPhaseAnchorPersistentId = 0;
                                        SaveInfo.ModularPhaseAnchorName = "None Loaded";
                                        GUILayout.Label(string.Format("No circular Probe/Relay satellites orbiting {0}.", body != null ? body.bodyName : "Target"), warningStyle);
                                    }
                                    else
                                    {
                                        modularPhaseAnchorIdx = Mathf.Clamp(modularPhaseAnchorIdx, 0, phaseAnchors.Count - 1);
                                        if (GUILayout.Button("<", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                        {
                                            modularPhaseAnchorIdx = (modularPhaseAnchorIdx - 1 + phaseAnchors.Count) % phaseAnchors.Count;
                                            SyncModularToPhaseAnchor(phaseAnchors[modularPhaseAnchorIdx]);
                                        }
                                        GUILayout.Space(6f);
                                        OrbitingVesselTarget anchor = phaseAnchors[modularPhaseAnchorIdx];
                                        SaveInfo.ModularPhaseAnchorPersistentId = anchor.PersistentId;
                                        SaveInfo.ModularPhaseAnchorName = anchor.Name;
                                        GUILayout.Label(string.Format("{0} (~{1:N0} km, {2:0.#}\u00b0)", anchor.Name, anchor.OrbitAltMeters / 1000.0, anchor.ExactInclinationDeg), valueLabelStyle);
                                        GUILayout.FlexibleSpace();
                                        if (GUILayout.Button(">", BtnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
                                        {
                                            modularPhaseAnchorIdx = (modularPhaseAnchorIdx + 1) % phaseAnchors.Count;
                                            SyncModularToPhaseAnchor(phaseAnchors[modularPhaseAnchorIdx]);
                                        }
                                    }
                                }
                                if (phaseAnchors.Count > 0)
                                {
                                    GUILayout.Space(2f);
                                    DrawPhaseSpacingPresetsWrapped(ref SaveInfo.ModularPhaseDeg);
                                }
                            });
                    }

                    // 11. Optional Repair Panel Bonus
                    if (ShouldShowModule(SaveInfo.ModularRepairBonus, isCore: true))
                    {
                        renderedCount++;
                        DrawModularObjectiveCard(
                            "core:repair",
                            "Optional Repair Panel Bonus",
                            "Include an optional EVA Repair Panel objective.",
                            SaveInfo.ModularRepairBonus,
                            SaveInfo.ModularRepairBonus || canAddMore,
                            hasConfigUI: false,
                            next => SaveInfo.ModularRepairBonus = next,
                            null);
                    }
                }

                // 12. External Add-On Modular Objectives
                if (modularFilter != ModularModuleFilter.Core && availableExtCount > 0)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label(string.Format("Add-On Objectives ({0})", availableExtCount), goldHeaderStyle);
                    GUILayout.Space(2f);

                    for (int i = 0; i < extModules.Count; i++)
                    {
                        MC3ModularModule mod = extModules[i];
                        if (!MC3Api.SafeIsAvailable(mod, body, SaveInfo.ModularMode))
                            continue;

                        bool enabled = MC3Api.SafeIsEnabled(mod);
                        if (!ShouldShowModule(enabled, isCore: false))
                            continue;

                        renderedCount++;
                        string title = string.IsNullOrEmpty(mod.DisplayName) ? mod.Id : mod.DisplayName;
                        string subtitle = !string.IsNullOrEmpty(mod.Description) ? mod.Description : "External add-on objective.";
                        DrawModularObjectiveCard(
                            "addon:" + mod.Id,
                            title,
                            subtitle,
                            enabled,
                            enabled || canAddMore,
                            hasConfigUI: mod.DrawConfigUI != null,
                            next => MC3Api.SafeSetEnabled(mod, next),
                            () =>
                            {
                                if (mod.DrawConfigUI == null)
                                    return;
                                try { mod.DrawConfigUI(body, SaveInfo.ModularMode); }
                                catch (Exception ex) { Debug.LogWarning("[MC3Api] Modular DrawConfigUI error (" + mod.Id + "): " + ex.Message); }
                            });
                    }
                }

                if (renderedCount == 0)
                {
                    string emptyMsg = modularFilter == ModularModuleFilter.Enabled
                        ? "No objectives are enabled yet. Switch to 'All' or 'Core' to add objectives."
                        : "No Add-On objectives are available for this body or mission mode.";
                    GUILayout.Label(emptyMsg, smallMutedStyle);
                }
            }
        }

        private void DrawModularFilterBar(int enabledCount, int availableExtCount)
        {
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("All", modularFilter == ModularModuleFilter.All ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(76f), GUILayout.Height(24f)))
                    modularFilter = ModularModuleFilter.All;
                GUILayout.Space(4f);
                if (GUILayout.Button(string.Format("Enabled ({0})", enabledCount), modularFilter == ModularModuleFilter.Enabled ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(104f), GUILayout.Height(24f)))
                    modularFilter = ModularModuleFilter.Enabled;
                GUILayout.Space(4f);
                if (GUILayout.Button("Core", modularFilter == ModularModuleFilter.Core ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(76f), GUILayout.Height(24f)))
                    modularFilter = ModularModuleFilter.Core;
                GUILayout.Space(4f);
                if (GUILayout.Button(string.Format("Add-Ons ({0})", availableExtCount), modularFilter == ModularModuleFilter.AddOns ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(112f), GUILayout.Height(24f)))
                    modularFilter = ModularModuleFilter.AddOns;

                GUILayout.FlexibleSpace();
                GUIStyle countPill = (enabledCount >= 1 && enabledCount <= 4) ? statusPillReadyStyle : statusPillWarnStyle;
                GUILayout.Label(string.Format("Selected: {0} / 4", enabledCount), countPill, GUILayout.ExpandWidth(false), GUILayout.Height(22f));
            }
        }

        private bool ShouldShowModule(bool isEnabled, bool isCore)
        {
            switch (modularFilter)
            {
                case ModularModuleFilter.Enabled:
                    return isEnabled;
                case ModularModuleFilter.Core:
                    return isCore;
                case ModularModuleFilter.AddOns:
                    return !isCore;
                default:
                    return true;
            }
        }

        // Renders a full-width "Shipping Operations"-style objective card:
        // Line 1: Procedural 18x18 icon + green accent title + right-aligned Enable/Disable & Configure/Hide buttons.
        // Line 2: Muted subtitle underneath, plus optional expanded configuration body.
        private void DrawModularObjectiveCard(
            string key,
            string title,
            string subtitle,
            bool isEnabled,
            bool canToggle,
            bool hasConfigUI,
            Action<bool> onToggleChanged,
            Action drawConfigUI)
        {
            using (new GUILayout.VerticalScope(isEnabled ? selectedBoxStyle : subtleCardStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D icon = dossierIcons != null ? dossierIcons.GetModularObjectiveIcon(key) : null;
                    if (icon != null)
                    {
                        Color prev = GUI.color;
                        if (!isEnabled && !canToggle)
                            GUI.color = new Color(0.75f, 0.78f, 0.84f, 0.55f);
                        DrawInlineIcon(icon, 18f);
                        GUI.color = prev;
                        GUILayout.Space(6f);
                    }

                    GUIStyle titleStyle = (isEnabled || canToggle) ? cardGreenTitleStyle : smallMutedStyle;
                    GUILayout.Label(title, titleStyle);
                    GUILayout.FlexibleSpace();

                    if (isEnabled && hasConfigUI && drawConfigUI != null)
                    {
                        bool expanded = IsModularCardExpanded(key);
                        if (GUILayout.Button(expanded ? "Hide \u25b4" : "Configure \u25be", BtnStyle, GUILayout.Width(96f), GUILayout.Height(22f)))
                            SetModularCardExpanded(key, !expanded);
                        GUILayout.Space(4f);
                    }

                    GUI.enabled = canToggle;
                    string toggleLabel = isEnabled ? "Enabled \u2713" : "Enable";
                    GUIStyle toggleStyle = isEnabled ? activeToggleBtnStyle : BtnStyle;
                    if (GUILayout.Button(toggleLabel, toggleStyle, GUILayout.Width(90f), GUILayout.Height(22f)))
                    {
                        bool next = !isEnabled;
                        if (next)
                            SetModularCardExpanded(key, true);
                        onToggleChanged?.Invoke(next);
                    }
                    GUI.enabled = true;
                }

                if (!string.IsNullOrEmpty(subtitle))
                    GUILayout.Label(subtitle, smallMutedStyle);

                if (isEnabled && hasConfigUI && drawConfigUI != null && IsModularCardExpanded(key))
                {
                    GUILayout.Space(4f);
                    drawConfigUI();
                }
            }
            GUILayout.Space(3f);
        }

        // Clean 2-column modifier card with zero horizontal clipping across themes.
        private void DrawModularModifiersCard()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Challenge Modifiers (Payout Multipliers)", sectionTitleStyle);
                if (SaveInfo.ModularUseEvaAttach && SaveInfo.ModularTightOrbit)
                    SaveInfo.ModularTightOrbit = false;

                using (new GUILayout.HorizontalScope())
                {
                    GUI.enabled = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit && !SaveInfo.ModularUseEvaAttach;
                    SaveInfo.ModularTightOrbit = GUILayout.Toggle(SaveInfo.ModularTightOrbit, " Tight Orbit (+25% Funds/Rep)", GUILayout.Width(285f));
                    GUI.enabled = true;
                    SaveInfo.ModularRushDeadline = GUILayout.Toggle(SaveInfo.ModularRushDeadline, " Rush Deadline (+20%, 0.5x Time)");
                }
                GUILayout.Space(2f);
                SaveInfo.ModularOverCapacityBonus = GUILayout.Toggle(SaveInfo.ModularOverCapacityBonus, " Over-Capacity Bonus (Extra Crew Seats)");
            }
        }

        // Wraps constellation phase presets across clean rows so 5 buttons never clip.
        private void DrawPhaseSpacingPresetsWrapped(ref double phaseDeg)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Spacing:", smallMutedStyle, GUILayout.Width(58f));
                DrawPhasePresetBtn("180\u00b0 (2-Sat)", 180.0, ref phaseDeg);
                GUILayout.Space(3f);
                DrawPhasePresetBtn("120\u00b0 Ahead", 120.0, ref phaseDeg);
                GUILayout.Space(3f);
                DrawPhasePresetBtn("120\u00b0 Behind", -120.0, ref phaseDeg);
                GUILayout.Space(3f);
                DrawPhasePresetBtn("90\u00b0 Ahead", 90.0, ref phaseDeg);
                GUILayout.Space(3f);
                DrawPhasePresetBtn("90\u00b0 Behind", -90.0, ref phaseDeg);
                GUILayout.FlexibleSpace();
            }
        }
    }
}
