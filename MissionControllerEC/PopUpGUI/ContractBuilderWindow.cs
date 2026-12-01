using System;
using System.Collections.Generic;
using System.Linq;
using ClickThroughFix;
using Contracts;
using KSP.UI.Screens;
using MissionControllerEC.MCEContracts;
using ToolbarControl_NS;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC
{
    /// <summary>
    /// Modern ClickThroughBlocker-backed Custom Contract Builder backed by <see cref="CustomContractRegistry"/>,
    /// live objective &amp; payout previews, and multi-agency Finance Committee Sponsor Bids.
    /// </summary>
    internal class ContractBuilderWindow : MonoBehaviour
    {
        private enum FilterGroupScope
        {
            All = 0,
            Stock = 1,
            MissionController = 2,
            Mod = 3
        }

        private const float WindowWidth = 650f;
        private const int WindowId = 48291736;
        private const int MaxTourists = 6;
        private const int MaxTabsPerRow = 6;
        private const double SecondsPerKerbinDay = 21600.0;
        private const double SecondsPerKerbinMonth = 648000.0;

        private static ContractBuilderWindow instance;
        private static Texture2D windowBgTex;
        private static Texture2D boxBgTex;
        private static Rect windowRect = new Rect(
            Math.Max(20f, (Screen.width - WindowWidth) * 0.5f),
            Math.Max(20f, (Screen.height - 640f) * 0.5f),
            WindowWidth,
            640f);
        private static int activeTabIndex;

        private ToolbarControl toolbarButton;
        private readonly Settings settings = new Settings("Config.cfg");
        private readonly List<SupplyVesselList> vessels = new List<SupplyVesselList>();
        private int selectedVesselIndex;
        private int selectedResourceIndex;
        private string comSatAltInput = string.Empty;
        private string supplyAmountInput = string.Empty;
        private string filterSearchText = string.Empty;
        private string filterStatusMessage = string.Empty;
        private string bidStatusMessage = string.Empty;
        private FilterGroupScope filterScope = FilterGroupScope.All;
        private Vector2 bodyScrollPos;

        private bool stylesInitialized;
        private GUIStyle windowStyle;
        private GUIStyle boxStyle;
        private GUIStyle sectionTitleStyle;
        private GUIStyle mutedLabelStyle;
        private GUIStyle valueLabelStyle;
        private GUIStyle statusPendingStyle;
        private GUIStyle statusActiveStyle;
        private GUIStyle statusDraftStyle;
        private GUIStyle warningStyle;
        private GUIStyle activeTabStyle;
        private GUIStyle normalTabStyle;
        private GUIStyle activeToggleBtnStyle;

        internal static bool IsOpen => instance != null;
        internal static bool HasTrackedVessels => instance != null && instance.vessels.Count > 0;
        internal static string DefaultResourceFallback => instance != null ? instance.GetDefaultResourceName() : "LiquidFuel";

        internal static void Open(ToolbarControl toolbarBtn)
        {
            if (HighLogic.LoadedScene != GameScenes.SPACECENTER)
                return;

            if (instance != null)
            {
                instance.toolbarButton = toolbarBtn;
                instance.RefreshState();
                return;
            }

            GameObject host = new GameObject("MCE_ContractBuilderWindow");
            instance = host.AddComponent<ContractBuilderWindow>();
            instance.toolbarButton = toolbarBtn;
            instance.InitializeData();
        }

        internal static void Close()
        {
            BodySelection.CloseIfOpen();
            ContractBidWindow.Close();

            if (instance == null)
                return;

            ContractBuilderWindow closing = instance;
            instance = null;

            if (closing.toolbarButton != null)
                closing.toolbarButton.SetFalse();

            Destroy(closing.gameObject);
        }

        private void Awake()
        {
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            if (instance == this)
                instance = null;
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            Close();
        }

        private void InitializeData()
        {
            if (settings.FileExists)
                settings.Load();

            CustomContractRegistry.EnsureAllDefaults(GetDefaultResourceName());

            RefreshVessels();
            SyncResourceIndex();
            SyncNumericTextFields();
        }

        private void RefreshState()
        {
            RefreshVessels();
            SyncResourceIndex();
            SyncNumericTextFields();
        }

        internal void RefreshVesselsFromRegistry()
        {
            RefreshVessels();
        }

        private string GetDefaultResourceName()
        {
            if (settings.SupplyResourceList != null && settings.SupplyResourceList.Count > 0)
                return settings.SupplyResourceList[0];
            return "LiquidFuel";
        }

        private void RefreshVessels()
        {
            vessels.Clear();
            if (FlightGlobals.Vessels != null)
            {
                foreach (Vessel v in FlightGlobals.Vessels)
                {
                    if (v == null)
                        continue;

                    if (v.vesselType == VesselType.Station || v.vesselType == VesselType.Base)
                    {
                        string cleanName = v.name != null ? v.name.Replace("(unloaded)", "").Trim() : "Unnamed Vessel";
                        vessels.Add(new SupplyVesselList(cleanName, v.id.ToString(), v.mainBody));
                    }
                }
            }

            if (vessels.Count == 0)
            {
                selectedVesselIndex = 0;
                return;
            }

            IReadOnlyList<CustomContractDefinition> defs = CustomContractRegistry.Definitions;
            string activeId = (activeTabIndex >= 0 && activeTabIndex < defs.Count) ? defs[activeTabIndex].Id : string.Empty;
            string matchId = string.Equals(activeId, "ResourceSupply", StringComparison.Ordinal)
                ? SaveInfo.SupplyVesId
                : SaveInfo.crewVesid;
            int foundIdx = vessels.FindIndex(v => v.vesselId == matchId);
            selectedVesselIndex = foundIdx >= 0 ? foundIdx : Math.Min(selectedVesselIndex, vessels.Count - 1);
            ApplySelectedVesselToSaveInfo();
        }

        private void ApplySelectedVesselToSaveInfo()
        {
            if (vessels.Count == 0 || selectedVesselIndex < 0 || selectedVesselIndex >= vessels.Count)
                return;

            SupplyVesselList sel = vessels[selectedVesselIndex];
            int bodyIdx = sel.body != null ? sel.body.flightGlobalsIndex : 1;

            SaveInfo.crewVesName = sel.vesselName;
            SaveInfo.crewVesid = sel.vesselId;
            SaveInfo.crewBodyIDX = bodyIdx;

            SaveInfo.SupplyVesName = sel.vesselName;
            SaveInfo.SupplyVesId = sel.vesselId;
            SaveInfo.SupplyBodyIDX = bodyIdx;
        }

        private void SyncResourceIndex()
        {
            if (settings.SupplyResourceList == null || settings.SupplyResourceList.Count == 0)
            {
                selectedResourceIndex = 0;
                return;
            }

            int idx = settings.SupplyResourceList.FindIndex(r => string.Equals(r, SaveInfo.ResourceName, StringComparison.OrdinalIgnoreCase));
            selectedResourceIndex = idx >= 0 ? idx : 0;
            SaveInfo.ResourceName = settings.SupplyResourceList[selectedResourceIndex];
        }

        private void SyncNumericTextFields()
        {
            comSatAltInput = Math.Round(SaveInfo.comSatmaxOrbital).ToString("F0");
            supplyAmountInput = Math.Round(SaveInfo.supplyAmount).ToString("F0");
        }

        private void InitStyles()
        {
            if (stylesInitialized)
                return;

            stylesInitialized = true;
            GUI.skin = HighLogic.Skin;

            if (windowBgTex == null)
            {
                windowBgTex = new Texture2D(1, 1);
                windowBgTex.SetPixel(0, 0, new Color(0.11f, 0.13f, 0.16f, 0.96f));
                windowBgTex.Apply();
            }

            if (boxBgTex == null)
            {
                boxBgTex = new Texture2D(1, 1);
                boxBgTex.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.10f, 0.90f));
                boxBgTex.Apply();
            }

            windowStyle = new GUIStyle(HighLogic.Skin.window);
            windowStyle.normal.background = windowBgTex;
            windowStyle.onNormal.background = windowBgTex;
            windowStyle.focused.background = windowBgTex;
            windowStyle.onFocused.background = windowBgTex;
            windowStyle.active.background = windowBgTex;
            windowStyle.onActive.background = windowBgTex;

            boxStyle = new GUIStyle(HighLogic.Skin.box);
            boxStyle.normal.background = boxBgTex;

            sectionTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13
            };

            mutedLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.84f, 0.88f, 0.93f) }
            };

            valueLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            statusPendingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.82f, 0.25f) }
            };

            statusActiveStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.92f, 0.55f) }
            };

            statusDraftStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.72f, 0.85f, 1f) }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.48f, 0.38f) }
            };

            normalTabStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12
            };

            activeTabStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.88f, 0.35f) },
                hover = { textColor = new Color(1f, 0.88f, 0.35f) }
            };

            activeToggleBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.95f, 0.6f) },
                hover = { textColor = new Color(0.45f, 0.95f, 0.6f) }
            };
        }

        private void OnGUI()
        {
            InitStyles();
            GUI.skin = HighLogic.Skin;

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                "Mission Controller — Custom Contract Builder",
                windowStyle,
                GUILayout.Width(WindowWidth));
        }

        private void DrawWindow(int id)
        {
            IReadOnlyList<CustomContractDefinition> defs = CustomContractRegistry.Definitions;
            int filterTabIndex = defs.Count;
            if (activeTabIndex < 0 || activeTabIndex > filterTabIndex)
                activeTabIndex = 0;

            using (new GUILayout.VerticalScope())
            {
                DrawTabBar(defs, filterTabIndex);
                GUILayout.Space(6f);

                bodyScrollPos = GUILayout.BeginScrollView(bodyScrollPos, GUILayout.Height(470f));
                if (activeTabIndex == filterTabIndex)
                {
                    DrawContractFiltersTab();
                }
                else
                {
                    DrawRegisteredContractTab(defs[activeTabIndex]);
                }
                GUILayout.EndScrollView();

                GUILayout.Space(6f);
                DrawFooter();
            }

            GUI.DragWindow();
        }

        private void DrawTabBar(IReadOnlyList<CustomContractDefinition> defs, int filterTabIndex)
        {
            int totalTabs = defs.Count + 1;
            for (int rowStart = 0; rowStart < totalTabs; rowStart += MaxTabsPerRow)
            {
                int rowEnd = Math.Min(totalTabs, rowStart + MaxTabsPerRow);
                using (new GUILayout.HorizontalScope())
                {
                    for (int i = rowStart; i < rowEnd; i++)
                    {
                        bool isFilter = i == filterTabIndex;
                        string baseLabel = isFilter ? "Contract Filters" : defs[i].TabLabel;
                        string badge = isFilter ? string.Empty : GetTabBadge(defs[i]);
                        string label = string.IsNullOrEmpty(badge) ? baseLabel : baseLabel + " " + badge;
                        GUIStyle style = i == activeTabIndex ? activeTabStyle : normalTabStyle;

                        if (GUILayout.Button(label, style, GUILayout.Height(28f)) && activeTabIndex != i)
                        {
                            BodySelection.CloseIfOpen();
                            ContractBidWindow.Close();
                            bidStatusMessage = string.Empty;
                            activeTabIndex = i;
                            if (!isFilter)
                            {
                                defs[i].EnsureDefaults?.Invoke();
                                defs[i].OnTabSelected?.Invoke(this);
                            }
                            SyncNumericTextFields();
                        }
                    }
                }
            }
        }

        private static string GetTabBadge(CustomContractDefinition def)
        {
            if (def.FindExistingContract() != null)
                return "[MC]";
            if (def.IsPending != null && def.IsPending())
                return "*";
            return string.Empty;
        }

        private void DrawFooter()
        {
            int pendingCount = CustomContractRegistry.CountPendingLegacyOffers();
            using (new GUILayout.HorizontalScope())
            {
                if (!string.IsNullOrEmpty(bidStatusMessage))
                {
                    GUILayout.Label(bidStatusMessage, statusPendingStyle);
                }
                else
                {
                    GUILayout.Label("Queued Flags: " + pendingCount, mutedLabelStyle, GUILayout.Width(130f));
                }

                if (pendingCount > 0)
                {
                    if (GUILayout.Button("Clear Queued Flags", GUILayout.Width(155f), GUILayout.Height(28f)))
                    {
                        CustomContractRegistry.ClearAllPendingLegacyOffers();
                    }
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Close", GUILayout.Width(110f), GUILayout.Height(28f)))
                {
                    Close();
                }
            }
        }

        private void DrawRegisteredContractTab(CustomContractDefinition def)
        {
            def.EnsureDefaults?.Invoke();
            DrawStatusCard(def);
            def.DrawConfigUI?.Invoke(this);
            DrawPreviewAndSolicit(def);
        }

        #region Tab Field Editors

        internal void DrawComSatFields()
        {
            CelestialBody body = Tools.GetSafeBody(SaveInfo.comSatBodyName);
            double minOrbit = (body != null ? body.atmosphereDepth : 70000) + 1000;
            SaveInfo.comSatmaxOrbital = Math.Max(minOrbit, SaveInfo.comSatmaxOrbital);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Target Body & Orbit", sectionTitleStyle);
                DrawBodySelectorRow(
                    body,
                    idx =>
                    {
                        SaveInfo.comSatBodyName = idx;
                        CelestialBody newBody = Tools.GetSafeBody(idx);
                        double newMin = (newBody != null ? newBody.atmosphereDepth : 70000) + 1000;
                        SaveInfo.comSatmaxOrbital = Math.Max(newMin, SaveInfo.comSatmaxOrbital);
                        SyncNumericTextFields();
                    },
                    () => BodySelection.StartBodySelection(() =>
                    {
                        CelestialBody picked = Tools.GetSafeBody(SaveInfo.comSatBodyName);
                        double pickedMin = (picked != null ? picked.atmosphereDepth : 70000) + 1000;
                        SaveInfo.comSatmaxOrbital = Math.Max(pickedMin, SaveInfo.comSatmaxOrbital);
                        SyncNumericTextFields();
                    }, comsat: true));

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Target Apoapsis (m):", mutedLabelStyle, GUILayout.Width(150f));
                    string edited = GUILayout.TextField(comSatAltInput, GUILayout.Width(110f));
                    if (edited != comSatAltInput)
                    {
                        comSatAltInput = edited;
                        double parsed;
                        if (double.TryParse(edited, out parsed) && !double.IsNaN(parsed) && !double.IsInfinity(parsed))
                            SaveInfo.comSatmaxOrbital = Math.Max(minOrbit, parsed);
                    }
                    if (GUILayout.Button("Low", GUILayout.Width(55f)))
                    {
                        SaveInfo.comSatmaxOrbital = minOrbit + 29000;
                        SyncNumericTextFields();
                    }
                    if (GUILayout.Button("High", GUILayout.Width(55f)))
                    {
                        SaveInfo.comSatmaxOrbital = minOrbit + 249000;
                        SyncNumericTextFields();
                    }
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(string.Format("PeA: {0:N0} m", Math.Max(minOrbit - 500, SaveInfo.comSatmaxOrbital - 1000)), mutedLabelStyle);
                }

                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("-10 km")) { AdjustComSatAlt(-10000, minOrbit); }
                    if (GUILayout.Button("-1 km")) { AdjustComSatAlt(-1000, minOrbit); }
                    if (GUILayout.Button("+1 km")) { AdjustComSatAlt(1000, minOrbit); }
                    if (GUILayout.Button("+10 km")) { AdjustComSatAlt(10000, minOrbit); }
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Inclination:", mutedLabelStyle, GUILayout.Width(150f));
                    GUILayout.Label(string.Format("{0:0.#}°", SaveInfo.comSatminOrbital), valueLabelStyle, GUILayout.Width(65f));
                    if (GUILayout.Button("-10°")) { SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital - 10); }
                    if (GUILayout.Button("-1°")) { SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital - 1); }
                    if (GUILayout.Button("0°")) { SaveInfo.comSatminOrbital = 0; }
                    if (GUILayout.Button("+1°")) { SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital + 1); }
                    if (GUILayout.Button("+10°")) { SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital + 10); }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.ComSatContractName,
                ref SaveInfo.SatelliteConDesc);
        }

        private void AdjustComSatAlt(double delta, double minOrbit)
        {
            SaveInfo.comSatmaxOrbital = Math.Max(minOrbit, SaveInfo.comSatmaxOrbital + delta);
            SyncNumericTextFields();
        }

        private static double ClampInclination(double deg)
        {
            return Math.Max(-90.0, Math.Min(90.0, deg));
        }

        internal void DrawLandingOrbitFields()
        {
            CelestialBody body = Tools.GetSafeBody(SaveInfo.LandingOrbitIDX);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Destination & Mission Profile", sectionTitleStyle);
                DrawBodySelectorRow(
                    body,
                    idx => { SaveInfo.LandingOrbitIDX = idx; },
                    () => BodySelection.StartBodySelection(() => { }, landingOrbit: true));

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Objective:", mutedLabelStyle, GUILayout.Width(150f));
                    if (GUILayout.Button("Enter Orbit", SaveInfo.IsOrbitOrLanding ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.IsOrbitOrLanding = true;
                    if (GUILayout.Button("Land on Surface", !SaveInfo.IsOrbitOrLanding ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.IsOrbitOrLanding = false;
                }

                GUILayout.Space(4f);
                int minCrew = (SaveInfo.OrbitAllowCivs && SaveInfo.LandingOrbitCivilians > 0) ? 0 : 1;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("KSC Crew Required:", mutedLabelStyle, GUILayout.Width(150f));
                    if (GUILayout.Button("-", GUILayout.Width(36f)))
                        SaveInfo.LandingOrbitCrew = Math.Max(minCrew, SaveInfo.LandingOrbitCrew - 1);
                    GUILayout.Label(SaveInfo.LandingOrbitCrew.ToString(), valueLabelStyle, GUILayout.Width(36f));
                    if (GUILayout.Button("+", GUILayout.Width(36f)))
                        SaveInfo.LandingOrbitCrew++;
                    GUILayout.FlexibleSpace();
                }

                using (new GUILayout.HorizontalScope())
                {
                    bool allowCivs = GUILayout.Toggle(SaveInfo.OrbitAllowCivs, " Include Tourists (returned safely to Kerbin)");
                    if (allowCivs != SaveInfo.OrbitAllowCivs)
                    {
                        SaveInfo.OrbitAllowCivs = allowCivs;
                        if (!allowCivs)
                            SaveInfo.LandingOrbitCrew = Math.Max(1, SaveInfo.LandingOrbitCrew);
                    }
                }

                if (SaveInfo.OrbitAllowCivs)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Tourist Count (0-6):", mutedLabelStyle, GUILayout.Width(150f));
                        if (GUILayout.Button("-", GUILayout.Width(36f)))
                        {
                            SaveInfo.LandingOrbitCivilians = Math.Max(0, SaveInfo.LandingOrbitCivilians - 1);
                            if (SaveInfo.LandingOrbitCivilians == 0)
                                SaveInfo.LandingOrbitCrew = Math.Max(1, SaveInfo.LandingOrbitCrew);
                        }
                        GUILayout.Label(SaveInfo.LandingOrbitCivilians.ToString(), valueLabelStyle, GUILayout.Width(36f));
                        if (GUILayout.Button("+", GUILayout.Width(36f)))
                            SaveInfo.LandingOrbitCivilians = Math.Min(MaxTourists, SaveInfo.LandingOrbitCivilians + 1);
                        GUILayout.FlexibleSpace();
                    }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.LandingOrbitName,
                ref SaveInfo.LandingOrbitDesc);
        }

        internal void DrawSpaceStationFields()
        {
            CelestialBody body = Tools.GetSafeBody(SaveInfo.BuildSpaceStationIDX);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Station Location & Capacity", sectionTitleStyle);
                DrawBodySelectorRow(
                    body,
                    idx => { SaveInfo.BuildSpaceStationIDX = idx; },
                    () => BodySelection.StartBodySelection(() => { }, buildSpaceStation: true));

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Crew Capacity:", mutedLabelStyle, GUILayout.Width(150f));
                    if (GUILayout.Button("-", GUILayout.Width(36f)))
                        SaveInfo.BuildSpaceStationCrewAmount = Math.Max(1, SaveInfo.BuildSpaceStationCrewAmount - 1);
                    GUILayout.Label(SaveInfo.BuildSpaceStationCrewAmount.ToString(), valueLabelStyle, GUILayout.Width(36f));
                    if (GUILayout.Button("+", GUILayout.Width(36f)))
                        SaveInfo.BuildSpaceStationCrewAmount++;

                    GUILayout.Space(10f);
                    if (GUILayout.Button("2", GUILayout.Width(32f))) SaveInfo.BuildSpaceStationCrewAmount = 2;
                    if (GUILayout.Button("4", GUILayout.Width(32f))) SaveInfo.BuildSpaceStationCrewAmount = 4;
                    if (GUILayout.Button("8", GUILayout.Width(32f))) SaveInfo.BuildSpaceStationCrewAmount = 8;
                    if (GUILayout.Button("12", GUILayout.Width(36f))) SaveInfo.BuildSpaceStationCrewAmount = 12;
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.BuildSpaceStationName,
                ref SaveInfo.BuildSpaceStationDesc);
        }

        internal void DrawCrewTransferFields()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Target Vessel & Rotation Details", sectionTitleStyle);
                DrawVesselSelectorRow();

                GUILayout.Space(4f);
                int minCrew = (SaveInfo.transferTouristTrue && SaveInfo.transferTouristAmount > 0) ? 0 : 1;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("KSC Crew Required:", mutedLabelStyle, GUILayout.Width(150f));
                    if (GUILayout.Button("-", GUILayout.Width(36f)))
                        SaveInfo.crewAmount = Math.Max(minCrew, SaveInfo.crewAmount - 1);
                    GUILayout.Label(SaveInfo.crewAmount.ToString(), valueLabelStyle, GUILayout.Width(36f));
                    if (GUILayout.Button("+", GUILayout.Width(36f)))
                        SaveInfo.crewAmount++;
                    GUILayout.FlexibleSpace();
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Stay Duration:", mutedLabelStyle, GUILayout.Width(150f));
                    GUILayout.Label(Tools.formatTime(SaveInfo.crewTime), valueLabelStyle);
                }
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("- Month")) SaveInfo.crewTime = Math.Max(0, SaveInfo.crewTime - SecondsPerKerbinMonth);
                    if (GUILayout.Button("- Day")) SaveInfo.crewTime = Math.Max(0, SaveInfo.crewTime - SecondsPerKerbinDay);
                    if (GUILayout.Button("+ Day")) SaveInfo.crewTime += SecondsPerKerbinDay;
                    if (GUILayout.Button("+ Month")) SaveInfo.crewTime += SecondsPerKerbinMonth;
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    bool allowTourists = GUILayout.Toggle(SaveInfo.transferTouristTrue, " Include Tourists (returned safely to Kerbin)");
                    if (allowTourists != SaveInfo.transferTouristTrue)
                    {
                        SaveInfo.transferTouristTrue = allowTourists;
                        if (!allowTourists)
                            SaveInfo.crewAmount = Math.Max(1, SaveInfo.crewAmount);
                    }
                }

                if (SaveInfo.transferTouristTrue)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Tourist Count (0-6):", mutedLabelStyle, GUILayout.Width(150f));
                        if (GUILayout.Button("-", GUILayout.Width(36f)))
                        {
                            SaveInfo.transferTouristAmount = Math.Max(0, SaveInfo.transferTouristAmount - 1);
                            if (SaveInfo.transferTouristAmount == 0)
                                SaveInfo.crewAmount = Math.Max(1, SaveInfo.crewAmount);
                        }
                        GUILayout.Label(SaveInfo.transferTouristAmount.ToString(), valueLabelStyle, GUILayout.Width(36f));
                        if (GUILayout.Button("+", GUILayout.Width(36f)))
                            SaveInfo.transferTouristAmount = Math.Min(MaxTourists, SaveInfo.transferTouristAmount + 1);
                        GUILayout.FlexibleSpace();
                    }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.crewTransferName,
                ref SaveInfo.TransferCrewDesc);
        }

        internal void DrawResourceSupplyFields()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Target Vessel & Payload", sectionTitleStyle);
                DrawVesselSelectorRow();

                GUILayout.Space(4f);
                int resCount = settings.SupplyResourceList != null ? settings.SupplyResourceList.Count : 0;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Resource:", mutedLabelStyle, GUILayout.Width(150f));
                    if (GUILayout.Button("< Prev", GUILayout.Width(65f)) && resCount > 0)
                    {
                        selectedResourceIndex = Tools.CycleIndex(selectedResourceIndex, -1, resCount);
                        SaveInfo.ResourceName = settings.SupplyResourceList[selectedResourceIndex];
                    }
                    GUILayout.Label(SaveInfo.ResourceName, valueLabelStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Next >", GUILayout.Width(65f)) && resCount > 0)
                    {
                        selectedResourceIndex = Tools.CycleIndex(selectedResourceIndex, 1, resCount);
                        SaveInfo.ResourceName = settings.SupplyResourceList[selectedResourceIndex];
                    }
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Amount:", mutedLabelStyle, GUILayout.Width(150f));
                    string edited = GUILayout.TextField(supplyAmountInput, GUILayout.Width(100f));
                    if (edited != supplyAmountInput)
                    {
                        supplyAmountInput = edited;
                        double parsed;
                        if (double.TryParse(edited, out parsed) && !double.IsNaN(parsed) && !double.IsInfinity(parsed))
                            SaveInfo.supplyAmount = Math.Max(1.0, parsed);
                    }
                    if (GUILayout.Button("-1000")) AdjustSupplyAmount(-1000);
                    if (GUILayout.Button("-100")) AdjustSupplyAmount(-100);
                    if (GUILayout.Button("+100")) AdjustSupplyAmount(100);
                    if (GUILayout.Button("+1000")) AdjustSupplyAmount(1000);
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.SupplyContractName,
                ref SaveInfo.ResourceTransferConDesc);
        }

        private void AdjustSupplyAmount(double delta)
        {
            SaveInfo.supplyAmount = Math.Max(1.0, SaveInfo.supplyAmount + delta);
            SyncNumericTextFields();
        }

        private void DrawContractFiltersTab()
        {
            ContractFilterManager.SyncFromDifficultySettings();
            IReadOnlyList<ContractFilterEntry> catalog = ContractFilterManager.GetCatalog();

            List<ContractFilterEntry> visibleEntries = new List<ContractFilterEntry>();
            int totalDisabled = 0;
            string search = filterSearchText != null ? filterSearchText.Trim() : string.Empty;

            for (int i = 0; i < catalog.Count; i++)
            {
                ContractFilterEntry entry = catalog[i];
                if (!ContractFilterManager.IsContractEnabled(entry.ContractType))
                    totalDisabled++;

                if (filterScope == FilterGroupScope.Stock && entry.Group != ContractSourceGroup.Stock)
                    continue;
                if (filterScope == FilterGroupScope.MissionController && entry.Group != ContractSourceGroup.MissionController)
                    continue;
                if (filterScope == FilterGroupScope.Mod && entry.Group != ContractSourceGroup.Mod)
                    continue;

                if (!string.IsNullOrEmpty(search))
                {
                    bool match =
                        entry.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        entry.FullName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        entry.SourceName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!match)
                        continue;
                }

                visibleEntries.Add(entry);
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("All-Mod Contract Filter (Saved in In-Game Settings)", sectionTitleStyle);
                GUILayout.Label(
                    string.Format(
                        "Discovered {0} contract types ({1} disabled). Changes apply live and persist in your save's GameParameters.",
                        catalog.Count,
                        totalDisabled),
                    mutedLabelStyle);

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Search:", mutedLabelStyle, GUILayout.Width(55f));
                    filterSearchText = GUILayout.TextField(filterSearchText ?? string.Empty);
                    if (GUILayout.Button("Clear", GUILayout.Width(60f)))
                        filterSearchText = string.Empty;
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    DrawScopeButton("All", FilterGroupScope.All);
                    DrawScopeButton("Stock", FilterGroupScope.Stock);
                    DrawScopeButton("Mission Controller", FilterGroupScope.MissionController);
                    DrawScopeButton("Mods", FilterGroupScope.Mod);
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Enable Shown", GUILayout.Height(26f)))
                    {
                        ContractFilterManager.SetMultipleEnabled(visibleEntries, true);
                        filterStatusMessage = string.Format("Enabled {0} contract type(s).", visibleEntries.Count);
                    }
                    if (GUILayout.Button("Disable Shown", GUILayout.Height(26f)))
                    {
                        ContractFilterManager.SetMultipleEnabled(visibleEntries, false);
                        filterStatusMessage = string.Format("Disabled {0} contract type(s).", visibleEntries.Count);
                    }
                    if (GUILayout.Button("Clear Disabled Offers", GUILayout.Height(26f)))
                    {
                        int cleared = ContractFilterManager.ClearDisabledOfferedContracts();
                        filterStatusMessage = cleared > 0
                            ? string.Format("Withdrew {0} disabled offer(s) from Mission Control.", cleared)
                            : "No disabled offers currently in Mission Control.";
                    }
                }

                if (!string.IsNullOrEmpty(filterStatusMessage))
                {
                    GUILayout.Space(2f);
                    GUILayout.Label(filterStatusMessage, statusPendingStyle);
                }
            }

            if (visibleEntries.Count == 0)
            {
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    GUILayout.Label("No contract types match the current filter.", mutedLabelStyle);
                }
                return;
            }

            string currentGroupName = null;
            List<ContractFilterEntry> currentGroupItems = new List<ContractFilterEntry>();

            for (int i = 0; i < visibleEntries.Count; i++)
            {
                ContractFilterEntry entry = visibleEntries[i];
                if (!string.Equals(entry.SourceName, currentGroupName, StringComparison.Ordinal))
                {
                    if (currentGroupItems.Count > 0)
                    {
                        DrawFilterGroupBox(currentGroupName, currentGroupItems);
                        currentGroupItems.Clear();
                    }
                    currentGroupName = entry.SourceName;
                }
                currentGroupItems.Add(entry);
            }

            if (currentGroupItems.Count > 0)
                DrawFilterGroupBox(currentGroupName, currentGroupItems);
        }

        private void DrawScopeButton(string label, FilterGroupScope scope)
        {
            GUIStyle style = filterScope == scope ? activeToggleBtnStyle : GUI.skin.button;
            if (GUILayout.Button(label, style, GUILayout.Height(24f)))
                filterScope = scope;
        }

        private void DrawFilterGroupBox(string sourceName, List<ContractFilterEntry> entries)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(string.Format("{0} ({1})", sourceName, entries.Count), sectionTitleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("All On", GUILayout.Width(64f)))
                    {
                        ContractFilterManager.SetMultipleEnabled(entries, true);
                        filterStatusMessage = string.Format("Enabled all contracts in {0}.", sourceName);
                    }
                    if (GUILayout.Button("All Off", GUILayout.Width(64f)))
                    {
                        ContractFilterManager.SetMultipleEnabled(entries, false);
                        filterStatusMessage = string.Format("Disabled all contracts in {0}.", sourceName);
                    }
                }

                GUILayout.Space(2f);
                for (int i = 0; i < entries.Count; i++)
                {
                    ContractFilterEntry entry = entries[i];
                    bool wasEnabled = ContractFilterManager.IsContractEnabled(entry.ContractType);
                    using (new GUILayout.HorizontalScope())
                    {
                        bool nowEnabled = GUILayout.Toggle(wasEnabled, " " + entry.DisplayName, GUILayout.Width(285f));
                        if (nowEnabled != wasEnabled)
                        {
                            ContractFilterManager.SetContractEnabled(entry.ContractType, nowEnabled);
                            filterStatusMessage = string.Format("{0}: {1}", entry.DisplayName, nowEnabled ? "Enabled" : "Disabled");
                        }
                        GUILayout.Label(entry.FullName, mutedLabelStyle);
                    }
                }
            }
        }

        #endregion

        #region Shared UI Helpers

        private void DrawStatusCard(CustomContractDefinition def)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Contract existing = def.FindExistingContract();
                    bool isPending = def.IsPending != null && def.IsPending();

                    if (existing != null)
                    {
                        string agentName = existing.Agent != null
                            ? (!string.IsNullOrEmpty(existing.Agent.Title) ? existing.Agent.Title : existing.Agent.Name)
                            : null;
                        string stateText = existing.ContractState == Contract.State.Active
                            ? "Active in Mission Control"
                            : "Offered in Mission Control";
                        string labelText = !string.IsNullOrEmpty(agentName)
                            ? string.Format("{0}: {1} ({2})", def.DisplayTitle, stateText, agentName)
                            : string.Format("{0}: {1}", def.DisplayTitle, stateText);
                        GUILayout.Label(labelText, statusActiveStyle);
                    }
                    else if (isPending)
                    {
                        GUILayout.Label(def.DisplayTitle + ": Legacy Queue Flag Set", statusPendingStyle);
                    }
                    else
                    {
                        GUILayout.Label(def.DisplayTitle + ": Draft", statusDraftStyle);
                    }

                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Reset Defaults", GUILayout.Width(115f)))
                    {
                        def.ResetDefaults?.Invoke();
                        RefreshVessels();
                        SyncResourceIndex();
                        SyncNumericTextFields();
                    }
                }

                if (!def.MeetsTechRequirement() && !string.IsNullOrEmpty(def.TechWarning))
                {
                    GUILayout.Label("Note: " + def.TechWarning, warningStyle);
                }
            }
        }

        private void DrawBodySelectorRow(CelestialBody currentBody, Action<int> onIndexChanged, Action onOpenBodyPicker)
        {
            int bodyCount = FlightGlobals.Bodies != null ? FlightGlobals.Bodies.Count : 0;
            int currentIdx = currentBody != null ? currentBody.flightGlobalsIndex : 1;

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Target Body:", mutedLabelStyle, GUILayout.Width(150f));
                if (GUILayout.Button("< Prev", GUILayout.Width(65f)) && bodyCount > 1)
                {
                    int next = Tools.CycleIndex(currentIdx, -1, bodyCount, 1);
                    onIndexChanged?.Invoke(next);
                }

                GUILayout.Label(currentBody != null ? currentBody.bodyName : "Unknown", valueLabelStyle);
                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    onOpenBodyPicker?.Invoke();
                }

                if (GUILayout.Button("Next >", GUILayout.Width(65f)) && bodyCount > 1)
                {
                    int next = Tools.CycleIndex(currentIdx, 1, bodyCount, 1);
                    onIndexChanged?.Invoke(next);
                }
            }
        }

        private void DrawVesselSelectorRow()
        {
            if (vessels.Count == 0)
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("No Stations or Bases in flight. Set a vessel's type to Station or Base first.", warningStyle);
                    if (GUILayout.Button("Refresh", GUILayout.Width(75f)))
                        RefreshVessels();
                }
                return;
            }

            SupplyVesselList current = vessels[selectedVesselIndex];
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Target Vessel:", mutedLabelStyle, GUILayout.Width(150f));
                if (GUILayout.Button("< Prev", GUILayout.Width(65f)))
                {
                    selectedVesselIndex = Tools.CycleIndex(selectedVesselIndex, -1, vessels.Count);
                    ApplySelectedVesselToSaveInfo();
                }
                GUILayout.Label(
                    string.Format("{0} ({1})", current.vesselName, current.body != null ? current.body.bodyName : "?"),
                    valueLabelStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Next >", GUILayout.Width(65f)))
                {
                    selectedVesselIndex = Tools.CycleIndex(selectedVesselIndex, 1, vessels.Count);
                    ApplySelectedVesselToSaveInfo();
                }
                if (GUILayout.Button("Refresh", GUILayout.Width(65f)))
                    RefreshVessels();
            }
        }

        private void DrawTitleDescSection(ref string title, ref string description)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Contract Details", sectionTitleStyle);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Title:", mutedLabelStyle, GUILayout.Width(90f));
                    title = GUILayout.TextField(title ?? string.Empty, 100);
                }
                GUILayout.Space(4f);
                GUILayout.Label("Description:", mutedLabelStyle);
                description = GUILayout.TextArea(description ?? string.Empty, 500, GUILayout.Height(56f));
            }
        }

        private void DrawPreviewAndSolicit(CustomContractDefinition def)
        {
            CustomContractPreview preview = def.BuildPreview != null
                ? def.BuildPreview()
                : new CustomContractPreview();

            CelestialBody body = preview.TargetBody;
            MCE_IntergratedSettings3 mceSettings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            float payoutMult = mceSettings != null ? mceSettings.MCEContractPayoutMult : 1f;
            float bodyWeight = (GameVariables.Instance != null && body != null)
                ? GameVariables.Instance.GetContractDestinationWeight(body)
                : 1f;

            double estAdvance = Math.Round(preview.BaseAdvance * payoutMult * bodyWeight);
            double estCompletion = Math.Round(preview.BaseCompletion * payoutMult * bodyWeight);
            double estFailure = Math.Round(preview.BaseFailure * payoutMult * bodyWeight);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Objective & Reward Preview", sectionTitleStyle);
                GUILayout.Label(preview.Summary ?? string.Empty, mutedLabelStyle);
                GUILayout.Space(4f);
                GUILayout.Label(
                    string.Format(
                        "Est. Base Payout ({0:0.##}x mult, {1:0.##}x body):  Advance +${2:N0}  |  Completion +${3:N0}  |  Failure -${4:N0}  |  Rep {5}",
                        payoutMult, bodyWeight, estAdvance, estCompletion, estFailure, preview.RepRange ?? "-"),
                    mutedLabelStyle);
            }

            GUILayout.Space(4f);

            Contract existing = def.FindExistingContract();
            if (existing != null)
            {
                if (existing.ContractState == Contract.State.Offered)
                {
                    GUILayout.Label(
                        "An offer for this contract type is currently available in Mission Control.",
                        mutedLabelStyle);
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Withdraw Offer from Mission Control", GUILayout.Height(30f)))
                        {
                            existing.Withdraw();
                            def.SetPending?.Invoke(false);
                            GameEvents.Contract.onContractsListChanged.Fire();
                            bidStatusMessage = "Withdrew Mission Control offer — ready for new agency bids.";
                        }
                    }
                }
                else
                {
                    GUILayout.Label(
                        "A contract of this type is currently Active in Mission Control. Complete or cancel it before soliciting new bids.",
                        mutedLabelStyle);
                    if (def.IsPending != null && def.IsPending() && GUILayout.Button("Clear Queued Flag", GUILayout.Height(28f)))
                        def.SetPending?.Invoke(false);
                }
                return;
            }

            bool careerAvailable = ContractSystem.Instance != null;
            bool techReady = def.MeetsTechRequirement();

            if (!careerAvailable)
                GUILayout.Label("Contracts are only available in Career mode.", warningStyle);
            else if (!preview.IsValid && !string.IsNullOrEmpty(preview.InvalidReason))
                GUILayout.Label(preview.InvalidReason, warningStyle);

            using (new GUILayout.HorizontalScope())
            {
                GUI.enabled = careerAvailable && techReady && preview.IsValid;
                if (GUILayout.Button("Request Agency Bids...", GUILayout.Height(32f)))
                {
                    ContractBidWindow.Open(
                        def,
                        preview.TargetBody,
                        preview.PlayerTitle,
                        preview.Summary,
                        msg => { bidStatusMessage = msg; });
                }
                GUI.enabled = true;

                if (def.IsPending != null && def.IsPending())
                {
                    GUILayout.Space(6f);
                    if (GUILayout.Button("Clear Legacy Queue", GUILayout.Width(160f), GUILayout.Height(32f)))
                    {
                        def.SetPending?.Invoke(false);
                        bidStatusMessage = "Cleared legacy queue flag.";
                    }
                }
            }
        }

        #endregion
    }
}
