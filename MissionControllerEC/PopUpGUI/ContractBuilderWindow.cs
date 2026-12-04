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
    /// Modernized two-column Custom Mission Dossier backed by <see cref="CustomContractRegistry"/>,
    /// featuring visual mission selector tiles, dynamic planet &amp; orbit previews, one-click presets,
    /// live vessel telemetry, and multi-agency Sponsor Bids.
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

        private sealed class VesselTelemetry
        {
            public string SituationText = "In Flight";
            public int CrewCount;
            public int CrewCapacity;
            public readonly Dictionary<string, double> ResourceAmount = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, double> ResourceMax = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        }

        private const float WindowWidth = 840f;
        private const float WindowHeight = 760f;
        private const float BodyHeight = 598f;
        private const float SidebarScrollHeight = 556f;
        private const float SidebarWidth = 222f;
        private const int WindowId = 48291736;
        private const int MaxTourists = 6;
        private const double SecondsPerKerbinDay = 21600.0;
        private const double SecondsPerKerbinMonth = 648000.0;

        private static ContractBuilderWindow instance;
        private static Texture2D windowBgTex;
        private static Texture2D boxBgTex;
        private static Texture2D selectedBoxTex;
        private static Texture2D headerBgTex;
        private static Rect windowRect = new Rect(
            Math.Max(20f, (Screen.width - WindowWidth) * 0.5f),
            Math.Max(20f, (Screen.height - WindowHeight) * 0.5f),
            WindowWidth,
            WindowHeight);
        private static int activeTabIndex;
        private static int lastContractTabIndex;

        private ToolbarControl toolbarButton;
        private readonly RecoveryHistoryUI historyUI = new RecoveryHistoryUI();
        private readonly Settings settings = new Settings("../Config.cfg");
        private readonly List<SupplyVesselList> vessels = new List<SupplyVesselList>();
        private readonly Dictionary<string, VesselTelemetry> vesselTelemetry = new Dictionary<string, VesselTelemetry>(StringComparer.Ordinal);
        private int selectedVesselIndex;
        private int selectedResourceIndex;
        private string comSatAltInput = string.Empty;
        private string supplyAmountInput = string.Empty;
        private string filterSearchText = string.Empty;
        private string filterStatusMessage = string.Empty;
        private string bidStatusMessage = string.Empty;
        private FilterGroupScope filterScope = FilterGroupScope.All;
        private Vector2 sidebarScrollPos;
        private Vector2 bodyScrollPos;

        private bool stylesInitialized;
        private GUIStyle windowStyle;
        private GUIStyle boxStyle;
        private GUIStyle selectedBoxStyle;
        private GUIStyle headerBoxStyle;
        private GUIStyle mastheadTitleStyle;
        private GUIStyle breadcrumbStyle;
        private GUIStyle sectionTitleStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle smallMutedStyle;
        private GUIStyle mutedLabelStyle;
        private GUIStyle valueLabelStyle;
        private GUIStyle statusPendingStyle;
        private GUIStyle statusActiveStyle;
        private GUIStyle statusDraftStyle;
        private GUIStyle warningStyle;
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
            historyUI.DestroyTextures();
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
            vesselTelemetry.Clear();

            if (FlightGlobals.Vessels != null)
            {
                foreach (Vessel v in FlightGlobals.Vessels)
                {
                    if (v == null)
                        continue;

                    if (v.vesselType == VesselType.Station || v.vesselType == VesselType.Base)
                    {
                        string id = v.id.ToString();
                        string cleanName = v.name != null ? v.name.Replace("(unloaded)", "").Trim() : "Unnamed Vessel";
                        vessels.Add(new SupplyVesselList(cleanName, id, v.mainBody));
                        vesselTelemetry[id] = CaptureVesselTelemetry(v);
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

        private static VesselTelemetry CaptureVesselTelemetry(Vessel v)
        {
            VesselTelemetry tel = new VesselTelemetry
            {
                SituationText = FormatSituation(v)
            };

            if (v.protoVessel != null && v.protoVessel.protoPartSnapshots != null)
            {
                foreach (ProtoPartSnapshot part in v.protoVessel.protoPartSnapshots)
                {
                    if (part == null) continue;
                    tel.CrewCount += part.protoModuleCrew != null ? part.protoModuleCrew.Count : 0;
                    if (part.partInfo != null && part.partInfo.partPrefab != null)
                        tel.CrewCapacity += part.partInfo.partPrefab.CrewCapacity;

                    if (part.resources == null) continue;
                    foreach (ProtoPartResourceSnapshot res in part.resources)
                    {
                        if (res == null || string.IsNullOrEmpty(res.resourceName)) continue;
                        double prevAmt;
                        tel.ResourceAmount.TryGetValue(res.resourceName, out prevAmt);
                        tel.ResourceAmount[res.resourceName] = prevAmt + res.amount;

                        double prevMax;
                        tel.ResourceMax.TryGetValue(res.resourceName, out prevMax);
                        tel.ResourceMax[res.resourceName] = prevMax + res.maxAmount;
                    }
                }
            }
            else
            {
                tel.CrewCount = v.GetCrewCount();
                tel.CrewCapacity = v.GetCrewCapacity();
            }

            return tel;
        }

        private static string FormatSituation(Vessel v)
        {
            switch (v.situation)
            {
                case Vessel.Situations.LANDED:
                case Vessel.Situations.PRELAUNCH:
                    return string.Format("Landed on {0}", v.mainBody != null ? v.mainBody.bodyName : "Surface");
                case Vessel.Situations.SPLASHED:
                    return string.Format("Splashed on {0}", v.mainBody != null ? v.mainBody.bodyName : "Ocean");
                default:
                    double altKm = Math.Max(0.0, v.altitude / 1000.0);
                    return string.Format("Orbiting {0} (~{1:N0} km)", v.mainBody != null ? v.mainBody.bodyName : "Body", altKm);
            }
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

            windowBgTex = MakeTex(windowBgTex, new Color(0.10f, 0.12f, 0.16f, 0.97f));
            boxBgTex = MakeTex(boxBgTex, new Color(0.06f, 0.08f, 0.11f, 0.92f));
            selectedBoxTex = MakeTex(selectedBoxTex, new Color(0.14f, 0.22f, 0.31f, 0.96f));
            headerBgTex = MakeTex(headerBgTex, new Color(0.08f, 0.13f, 0.19f, 0.96f));

            windowStyle = new GUIStyle(HighLogic.Skin.window);
            windowStyle.normal.background = windowBgTex;
            windowStyle.onNormal.background = windowBgTex;
            windowStyle.focused.background = windowBgTex;
            windowStyle.onFocused.background = windowBgTex;
            windowStyle.active.background = windowBgTex;
            windowStyle.onActive.background = windowBgTex;

            boxStyle = new GUIStyle(HighLogic.Skin.box);
            boxStyle.normal.background = boxBgTex;
            boxStyle.padding = new RectOffset(10, 10, 8, 8);

            selectedBoxStyle = new GUIStyle(HighLogic.Skin.box);
            selectedBoxStyle.normal.background = selectedBoxTex;
            selectedBoxStyle.padding = new RectOffset(10, 10, 8, 8);

            headerBoxStyle = new GUIStyle(HighLogic.Skin.box);
            headerBoxStyle.normal.background = headerBgTex;
            headerBoxStyle.padding = new RectOffset(10, 10, 6, 6);

            mastheadTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 14,
                normal = { textColor = Color.white }
            };

            breadcrumbStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.55f, 0.85f, 1f) }
            };

            sectionTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13
            };

            cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            smallMutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.75f, 0.82f, 0.90f) }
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
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.82f, 0.25f) }
            };

            statusActiveStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.92f, 0.55f) }
            };

            statusDraftStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.62f, 0.84f, 1f) }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.48f, 0.38f) }
            };

            activeToggleBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.95f, 0.6f) },
                hover = { textColor = new Color(0.45f, 0.95f, 0.6f) }
            };
        }

        private static Texture2D MakeTex(Texture2D existing, Color col)
        {
            if (existing != null)
                return existing;

            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, col);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (ContractBidWindow.IsOpen)
                return;

            InitStyles();
            GUI.skin = HighLogic.Skin;

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                "Mission Controller — Custom Mission Dossier",
                windowStyle,
                GUILayout.Width(WindowWidth));
        }

        private void DrawWindow(int id)
        {
            IReadOnlyList<CustomContractDefinition> defs = CustomContractRegistry.Definitions;
            int filterTabIndex = defs.Count;
            int historyTabIndex = filterTabIndex + 1;
            if (activeTabIndex < 0 || activeTabIndex > historyTabIndex)
                activeTabIndex = 0;

            using (new GUILayout.VerticalScope())
            {
                DrawMasthead(defs, filterTabIndex, historyTabIndex);
                GUILayout.Space(6f);

                using (new GUILayout.HorizontalScope(GUILayout.Height(BodyHeight)))
                {
                    DrawSidebarTiles(defs, filterTabIndex);
                    GUILayout.Space(8f);

                    using (new GUILayout.VerticalScope())
                    {
                        if (activeTabIndex == historyTabIndex)
                        {
                            historyUI.Draw(490f);
                        }
                        else
                        {
                            bodyScrollPos = GUILayout.BeginScrollView(bodyScrollPos, GUILayout.Height(BodyHeight));
                            if (activeTabIndex == filterTabIndex)
                                DrawContractFiltersTab();
                            else
                                DrawRegisteredContractTab(defs[activeTabIndex]);
                            GUILayout.EndScrollView();
                        }
                    }
                }

                GUILayout.Space(6f);
                DrawFooter();
            }

            GUI.DragWindow();
        }

        private void DrawMasthead(IReadOnlyList<CustomContractDefinition> defs, int filterTabIndex, int historyTabIndex)
        {
            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D emblem = ContractBuilderVisuals.GetMceEmblem();
                    Rect emblemSlot = GUILayoutUtility.GetRect(36f, 36f, GUILayout.Width(36f), GUILayout.Height(36f));
                    if (emblem != null)
                        GUI.DrawTexture(emblemSlot, emblem, ScaleMode.ScaleToFit);

                    GUILayout.Space(8f);

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label("MALKUTH MISSION DIRECTORATE — CUSTOM CONTRACT DESIGNER", mastheadTitleStyle);
                        string stepText = activeTabIndex == filterTabIndex
                            ? "Active View: All-Mod Contract Filters (Live Control of Mission Control Pool)"
                            : (activeTabIndex == historyTabIndex
                                ? "Active View: Stage Recovery History Ledger (Career Persistent)"
                                : "Workflow:  1. Choose Mission Type   >>   2. Configure Parameters & Presets   >>   3. Request Agency Bids");
                        GUILayout.Label(stepText, breadcrumbStyle);
                    }

                    GUILayout.FlexibleSpace();

                    DrawMastheadButton(
                        "Filters",
                        ContractBuilderVisuals.GetMissionIcon("ContractFilters"),
                        activeTabIndex == filterTabIndex,
                        () =>
                        {
                            int target = activeTabIndex == filterTabIndex ? lastContractTabIndex : filterTabIndex;
                            SelectTab(target, defs, filterTabIndex);
                        });

                    GUILayout.Space(6f);

                    DrawMastheadButton(
                        "Ledger",
                        ContractBuilderVisuals.GetMissionIcon("Ledger"),
                        activeTabIndex == historyTabIndex,
                        () =>
                        {
                            int target = activeTabIndex == historyTabIndex ? lastContractTabIndex : historyTabIndex;
                            SelectTab(target, defs, filterTabIndex);
                        });
                }
            }
        }

        private void DrawMastheadButton(string label, Texture2D icon, bool isActive, Action onClick)
        {
            GUIStyle style = isActive ? activeToggleBtnStyle : GUI.skin.button;
            GUIContent content = icon != null ? new GUIContent(" " + label, icon) : new GUIContent(label);
            if (GUILayout.Button(content, style, GUILayout.Width(96f), GUILayout.Height(34f)))
                onClick?.Invoke();
        }

        private void DrawSidebarTiles(IReadOnlyList<CustomContractDefinition> defs, int filterTabIndex)
        {
            using (new GUILayout.VerticalScope(boxStyle, GUILayout.Width(SidebarWidth)))
            {
                GUILayout.Label("Mission Templates", sectionTitleStyle);
                GUILayout.Space(4f);

                sidebarScrollPos = GUILayout.BeginScrollView(sidebarScrollPos, GUILayout.Height(SidebarScrollHeight));

                for (int i = 0; i < defs.Count; i++)
                {
                    CustomContractDefinition def = defs[i];
                    bool isSelected = activeTabIndex == i;

                    string statusText;
                    GUIStyle statusStyle;
                    Contract existing = def.FindExistingContract();
                    if (existing != null)
                    {
                        statusText = existing.ContractState == Contract.State.Active ? "ACTIVE IN MC" : "OFFERED IN MC";
                        statusStyle = statusActiveStyle;
                    }
                    else if (!def.MeetsTechRequirement())
                    {
                        statusText = "TECH LOCKED";
                        statusStyle = warningStyle;
                    }
                    else if (def.IsPending != null && def.IsPending())
                    {
                        statusText = "LEGACY QUEUED";
                        statusStyle = statusPendingStyle;
                    }
                    else
                    {
                        statusText = "READY";
                        statusStyle = statusDraftStyle;
                    }

                    if (DrawSidebarCard(def.TabLabel, statusText, statusStyle, ContractBuilderVisuals.GetMissionIcon(def.Id), isSelected))
                        SelectTab(i, defs, filterTabIndex);

                    GUILayout.Space(4f);
                }

                GUILayout.EndScrollView();
            }
        }

        private bool DrawSidebarCard(string label, string statusText, GUIStyle statusStyle, Texture2D icon, bool isSelected)
        {
            bool clicked = false;
            using (new GUILayout.VerticalScope(isSelected ? selectedBoxStyle : boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Rect iconSlot = GUILayoutUtility.GetRect(36f, 36f, GUILayout.Width(36f), GUILayout.Height(36f));
                    if (icon != null)
                        GUI.DrawTexture(iconSlot, icon, ScaleMode.ScaleToFit);

                    GUILayout.Space(6f);

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label(isSelected ? "> " + label : label, cardTitleStyle);
                        GUILayout.Label(statusText, statusStyle);
                    }
                }

                if (!isSelected && GUILayout.Button("Select", GUILayout.Height(20f)))
                    clicked = true;
            }
            return clicked;
        }

        private void SelectTab(int index, IReadOnlyList<CustomContractDefinition> defs, int filterTabIndex)
        {
            if (activeTabIndex == index)
                return;

            BodySelection.CloseIfOpen();
            ContractBidWindow.Close();
            bidStatusMessage = string.Empty;
            activeTabIndex = index;

            if (index >= 0 && index < filterTabIndex)
            {
                lastContractTabIndex = index;
                defs[index].EnsureDefaults?.Invoke();
                defs[index].OnTabSelected?.Invoke(this);
            }
            SyncNumericTextFields();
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
                    GUILayout.Label("Pick a mission template, customize parameters, then solicit KSP agency bids.", smallMutedStyle);
                }

                if (pendingCount > 0)
                {
                    GUILayout.Space(6f);
                    if (GUILayout.Button("Clear Queued Flags (" + pendingCount + ")", GUILayout.Width(175f), GUILayout.Height(26f)))
                        CustomContractRegistry.ClearAllPendingLegacyOffers();
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Close", GUILayout.Width(110f), GUILayout.Height(28f)))
                    Close();
            }
        }

        private void DrawRegisteredContractTab(CustomContractDefinition def)
        {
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
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("LKO Relay (120km)"))
                        ApplyComSatPreset(minOrbit + 49000, 0, (body != null ? body.bodyName : "Target") + " Equatorial Relay");
                    if (GUILayout.Button("High Sync (1,500km)"))
                        ApplyComSatPreset(minOrbit + 1429000, 0, (body != null ? body.bodyName : "Target") + " High ComSat");
                    if (GUILayout.Button("Polar Mapper (90°)"))
                        ApplyComSatPreset(minOrbit + 129000, 90, (body != null ? body.bodyName : "Target") + " Polar Relay");
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Target Body & Live Orbit Preview", sectionTitleStyle);
                DrawBodySelectorCard(
                    body,
                    true,
                    SaveInfo.comSatmaxOrbital,
                    SaveInfo.comSatminOrbital,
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

                GUILayout.Space(6f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Target Apoapsis (m):", mutedLabelStyle, GUILayout.Width(145f));
                    string edited = GUILayout.TextField(comSatAltInput, GUILayout.Width(105f));
                    if (edited != comSatAltInput)
                    {
                        comSatAltInput = edited;
                        double parsed;
                        if (double.TryParse(edited, out parsed) && !double.IsNaN(parsed) && !double.IsInfinity(parsed))
                            SaveInfo.comSatmaxOrbital = Math.Max(minOrbit, parsed);
                    }
                    if (GUILayout.Button("Low", GUILayout.Width(50f)))
                    {
                        SaveInfo.comSatmaxOrbital = minOrbit + 29000;
                        SyncNumericTextFields();
                    }
                    if (GUILayout.Button("High", GUILayout.Width(50f)))
                    {
                        SaveInfo.comSatmaxOrbital = minOrbit + 249000;
                        SyncNumericTextFields();
                    }
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(string.Format("PeA: {0:N0} m", Math.Max(minOrbit - 500, SaveInfo.comSatmaxOrbital - 1000)), smallMutedStyle);
                }

                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("-10 km")) AdjustComSatAlt(-10000, minOrbit);
                    if (GUILayout.Button("-1 km")) AdjustComSatAlt(-1000, minOrbit);
                    if (GUILayout.Button("+1 km")) AdjustComSatAlt(1000, minOrbit);
                    if (GUILayout.Button("+10 km")) AdjustComSatAlt(10000, minOrbit);
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Inclination:", mutedLabelStyle, GUILayout.Width(145f));
                    GUILayout.Label(string.Format("{0:0.#}°", SaveInfo.comSatminOrbital), valueLabelStyle, GUILayout.Width(60f));
                    if (GUILayout.Button("-10°")) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital - 10);
                    if (GUILayout.Button("-1°")) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital - 1);
                    if (GUILayout.Button("0°")) SaveInfo.comSatminOrbital = 0;
                    if (GUILayout.Button("+1°")) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital + 1);
                    if (GUILayout.Button("+10°")) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital + 10);
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.ComSatContractName,
                ref SaveInfo.SatelliteConDesc);
        }

        private void ApplyComSatPreset(double apoMeters, double inclinationDeg, string defaultTitle)
        {
            SaveInfo.comSatmaxOrbital = apoMeters;
            SaveInfo.comSatminOrbital = ClampInclination(inclinationDeg);
            if (string.IsNullOrWhiteSpace(SaveInfo.ComSatContractName))
                SaveInfo.ComSatContractName = defaultTitle;
            SyncNumericTextFields();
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
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("Orbit Excursion"))
                    {
                        SaveInfo.IsOrbitOrLanding = true;
                        SaveInfo.LandingOrbitCrew = 1;
                        SaveInfo.OrbitAllowCivs = false;
                        SaveInfo.LandingOrbitCivilians = 0;
                    }
                    if (GUILayout.Button("Surface Expedition"))
                    {
                        SaveInfo.IsOrbitOrLanding = false;
                        SaveInfo.LandingOrbitCrew = 2;
                        SaveInfo.OrbitAllowCivs = false;
                        SaveInfo.LandingOrbitCivilians = 0;
                    }
                    if (GUILayout.Button("VIP Tourist (+2)"))
                    {
                        SaveInfo.OrbitAllowCivs = true;
                        SaveInfo.LandingOrbitCrew = 1;
                        SaveInfo.LandingOrbitCivilians = 2;
                    }
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Destination & Mission Profile", sectionTitleStyle);
                DrawBodySelectorCard(
                    body,
                    SaveInfo.IsOrbitOrLanding,
                    120000,
                    0,
                    idx => { SaveInfo.LandingOrbitIDX = idx; },
                    () => BodySelection.StartBodySelection(() => { }, landingOrbit: true));

                GUILayout.Space(6f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Objective:", mutedLabelStyle, GUILayout.Width(145f));
                    if (GUILayout.Button("Enter Orbit", SaveInfo.IsOrbitOrLanding ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.IsOrbitOrLanding = true;
                    if (GUILayout.Button("Land on Surface", !SaveInfo.IsOrbitOrLanding ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.IsOrbitOrLanding = false;
                }

                GUILayout.Space(4f);
                int minCrew = (SaveInfo.OrbitAllowCivs && SaveInfo.LandingOrbitCivilians > 0) ? 0 : 1;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("KSC Crew Required:", mutedLabelStyle, GUILayout.Width(145f));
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
                        GUILayout.Label("Tourist Count (0-6):", mutedLabelStyle, GUILayout.Width(145f));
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
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("4-Crew Outpost")) SaveInfo.BuildSpaceStationCrewAmount = 4;
                    if (GUILayout.Button("8-Crew Research Hub")) SaveInfo.BuildSpaceStationCrewAmount = 8;
                    if (GUILayout.Button("12-Crew Gateway")) SaveInfo.BuildSpaceStationCrewAmount = 12;
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Station Location & Capacity", sectionTitleStyle);
                DrawBodySelectorCard(
                    body,
                    true,
                    150000,
                    12,
                    idx => { SaveInfo.BuildSpaceStationIDX = idx; },
                    () => BodySelection.StartBodySelection(() => { }, buildSpaceStation: true));

                GUILayout.Space(6f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Crew Capacity:", mutedLabelStyle, GUILayout.Width(145f));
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
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("7-Day Rotation"))
                    {
                        SaveInfo.crewAmount = 2;
                        SaveInfo.crewTime = SecondsPerKerbinDay * 7.0;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    if (GUILayout.Button("30-Day Stay"))
                    {
                        SaveInfo.crewAmount = 3;
                        SaveInfo.crewTime = SecondsPerKerbinMonth;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    if (GUILayout.Button("VIP Station Visit (+2)"))
                    {
                        SaveInfo.crewAmount = 1;
                        SaveInfo.crewTime = SecondsPerKerbinDay * 5.0;
                        SaveInfo.transferTouristTrue = true;
                        SaveInfo.transferTouristAmount = 2;
                    }
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Target Vessel & Rotation Details", sectionTitleStyle);
                DrawVesselSelectorCard(showResourceFill: false);

                GUILayout.Space(6f);
                int minCrew = (SaveInfo.transferTouristTrue && SaveInfo.transferTouristAmount > 0) ? 0 : 1;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("KSC Crew Required:", mutedLabelStyle, GUILayout.Width(145f));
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
                    GUILayout.Label("Stay Duration:", mutedLabelStyle, GUILayout.Width(145f));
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
                        GUILayout.Label("Tourist Count (0-6):", mutedLabelStyle, GUILayout.Width(145f));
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
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("Top-Up (500)")) SetSupplyAmount(500);
                    if (GUILayout.Button("Tanker (2,000)")) SetSupplyAmount(2000);
                    if (GUILayout.Button("Heavy Depot (5,000)")) SetSupplyAmount(5000);
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Target Vessel & Cargo Manifest", sectionTitleStyle);
                DrawVesselSelectorCard(showResourceFill: true);

                GUILayout.Space(6f);
                int resCount = settings.SupplyResourceList != null ? settings.SupplyResourceList.Count : 0;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Resource:", mutedLabelStyle, GUILayout.Width(145f));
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
                    GUILayout.Label("Amount:", mutedLabelStyle, GUILayout.Width(145f));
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

        private void SetSupplyAmount(double amount)
        {
            SaveInfo.supplyAmount = Math.Max(1.0, amount);
            SyncNumericTextFields();
        }

        private void AdjustSupplyAmount(double delta)
        {
            SetSupplyAmount(SaveInfo.supplyAmount + delta);
        }

        internal void DrawSampleReturnFields()
        {
            CelestialBody body = Tools.GetSafeBody(SaveInfo.SampleReturnBodyIDX);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("Crewed Sample Return"))
                    {
                        SaveInfo.SampleReturnAutomated = false;
                        SaveInfo.SampleReturnCrew = Math.Max(1, SaveInfo.SampleReturnCrew);
                    }
                    if (GUILayout.Button("Automated Probe Return"))
                    {
                        SaveInfo.SampleReturnAutomated = true;
                        SaveInfo.SampleReturnCrew = 0;
                    }
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Sample Target & Return Profile", sectionTitleStyle);
                DrawBodySelectorCard(
                    body,
                    false,
                    0,
                    0,
                    idx =>
                    {
                        int bodyCount = FlightGlobals.Bodies != null ? FlightGlobals.Bodies.Count : 0;
                        int current = body != null ? body.flightGlobalsIndex : idx;
                        int delta = (bodyCount > 1 && idx == Tools.CycleIndex(current, -1, bodyCount, 1)) ? -1 : 1;
                        SaveInfo.SampleReturnBodyIDX = CycleSolidNonHomeBody(current, delta);
                    },
                    () => BodySelection.StartBodySelection(() => { }, sampleReturn: true));

                GUILayout.Space(6f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Expedition Type:", mutedLabelStyle, GUILayout.Width(145f));
                    if (GUILayout.Button("Crewed Lander", !SaveInfo.SampleReturnAutomated ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.SampleReturnAutomated = false;
                        SaveInfo.SampleReturnCrew = Math.Max(1, SaveInfo.SampleReturnCrew);
                    }
                    if (GUILayout.Button("Automated Probe", SaveInfo.SampleReturnAutomated ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.SampleReturnAutomated = true;
                        SaveInfo.SampleReturnCrew = 0;
                    }
                }

                if (!SaveInfo.SampleReturnAutomated)
                {
                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Required Crew:", mutedLabelStyle, GUILayout.Width(145f));
                        if (GUILayout.Button("-", GUILayout.Width(36f)))
                            SaveInfo.SampleReturnCrew = Math.Max(1, SaveInfo.SampleReturnCrew - 1);
                        GUILayout.Label(SaveInfo.SampleReturnCrew.ToString(), valueLabelStyle, GUILayout.Width(36f));
                        if (GUILayout.Button("+", GUILayout.Width(36f)))
                            SaveInfo.SampleReturnCrew++;
                        GUILayout.FlexibleSpace();
                    }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.SampleReturnName,
                ref SaveInfo.SampleReturnDesc);
        }

        private static int CycleSolidNonHomeBody(int currentIdx, int delta)
        {
            if (FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0)
                return currentIdx;

            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            int count = FlightGlobals.Bodies.Count;
            for (int step = 1; step <= count; step++)
            {
                int next = ((currentIdx + delta * step) % count + count) % count;
                CelestialBody candidate = FlightGlobals.Bodies[next];
                if (candidate != null && candidate != home && candidate.hasSolidSurface && !candidate.isStar)
                    return candidate.flightGlobalsIndex;
            }
            return currentIdx;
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
                        bool nowEnabled = GUILayout.Toggle(wasEnabled, " " + entry.DisplayName, GUILayout.Width(250f));
                        if (nowEnabled != wasEnabled)
                        {
                            ContractFilterManager.SetContractEnabled(entry.ContractType, nowEnabled);
                            filterStatusMessage = string.Format("{0}: {1}", entry.DisplayName, nowEnabled ? "Enabled" : "Disabled");
                        }
                        GUILayout.Label(entry.FullName, smallMutedStyle);
                    }
                }
            }
        }

        #endregion

        #region Shared Dossier Helpers

        private void DrawStatusCard(CustomContractDefinition def)
        {
            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D icon = ContractBuilderVisuals.GetMissionIcon(def.Id);
                    Rect slot = GUILayoutUtility.GetRect(32f, 32f, GUILayout.Width(32f), GUILayout.Height(32f));
                    if (icon != null)
                        GUI.DrawTexture(slot, icon, ScaleMode.ScaleToFit);

                    GUILayout.Space(8f);

                    using (new GUILayout.VerticalScope())
                    {
                        Contract existing = def.FindExistingContract();
                        bool isPending = def.IsPending != null && def.IsPending();

                        GUILayout.Label(def.DisplayTitle, sectionTitleStyle);
                        if (existing != null)
                        {
                            string agentName = existing.Agent != null
                                ? (!string.IsNullOrEmpty(existing.Agent.Title) ? existing.Agent.Title : existing.Agent.Name)
                                : "Sponsor";
                            string stateText = existing.ContractState == Contract.State.Active
                                ? "Active in Mission Control"
                                : "Offered in Mission Control";
                            GUILayout.Label(string.Format("{0} ({1})", stateText, agentName), statusActiveStyle);
                        }
                        else if (isPending)
                        {
                            GUILayout.Label("Legacy Queue Flag Set", statusPendingStyle);
                        }
                        else
                        {
                            GUILayout.Label("Draft — Customize details below then solicit Sponsor Agency bids", statusDraftStyle);
                        }
                    }

                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Reset Defaults", GUILayout.Width(115f), GUILayout.Height(26f)))
                    {
                        def.ResetDefaults?.Invoke();
                        RefreshVessels();
                        SyncResourceIndex();
                        SyncNumericTextFields();
                    }
                }

                if (!def.MeetsTechRequirement() && !string.IsNullOrEmpty(def.TechWarning))
                    GUILayout.Label("Note: " + def.TechWarning, warningStyle);
            }
        }

        private void DrawBodySelectorCard(
            CelestialBody currentBody,
            bool showOrbitPreview,
            double apoMeters,
            double incDeg,
            Action<int> onIndexChanged,
            Action onOpenBodyPicker)
        {
            int bodyCount = FlightGlobals.Bodies != null ? FlightGlobals.Bodies.Count : 0;
            int currentIdx = currentBody != null ? currentBody.flightGlobalsIndex : 1;
            float bodyWeight = (GameVariables.Instance != null && currentBody != null)
                ? GameVariables.Instance.GetContractDestinationWeight(currentBody)
                : 1f;

            using (new GUILayout.HorizontalScope())
            {
                Texture2D preview = ContractBuilderVisuals.GetBodyPreviewTexture(currentBody, showOrbitPreview, apoMeters, incDeg);
                Rect previewSlot = GUILayoutUtility.GetRect(112f, 88f, GUILayout.Width(112f), GUILayout.Height(88f));
                if (preview != null)
                    GUI.DrawTexture(previewSlot, preview, ScaleMode.ScaleToFit);

                GUILayout.Space(10f);

                using (new GUILayout.VerticalScope())
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("< Prev", GUILayout.Width(65f)) && bodyCount > 1)
                            onIndexChanged?.Invoke(Tools.CycleIndex(currentIdx, -1, bodyCount, 1));

                        GUILayout.Space(6f);
                        GUILayout.Label(currentBody != null ? currentBody.bodyName : "Unknown", mastheadTitleStyle);
                        GUILayout.FlexibleSpace();

                        if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                            onOpenBodyPicker?.Invoke();

                        if (GUILayout.Button("Next >", GUILayout.Width(65f)) && bodyCount > 1)
                            onIndexChanged?.Invoke(Tools.CycleIndex(currentIdx, 1, bodyCount, 1));
                    }

                    GUILayout.Space(4f);
                    if (currentBody != null)
                    {
                        double g = currentBody.GeeASL;
                        string atmo = currentBody.atmosphere
                            ? string.Format("Atmo {0:N0} km", currentBody.atmosphereDepth / 1000.0)
                            : "Vacuum";
                        string surf = currentBody.hasSolidSurface ? "Solid Surface" : "Gas Giant";
                        GUILayout.Label(
                            string.Format("Gravity: {0:0.00}g   •   {1}   •   {2}", g, atmo, surf),
                            smallMutedStyle);
                        GUILayout.Label(
                            string.Format("Reward Weight: {0:0.##}x   •   Radius: {1:N0} km", bodyWeight, currentBody.Radius / 1000.0),
                            smallMutedStyle);
                    }
                }
            }
        }

        private void DrawVesselSelectorCard(bool showResourceFill)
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
            VesselTelemetry tel;
            vesselTelemetry.TryGetValue(current.vesselId, out tel);

            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("< Prev", GUILayout.Width(65f)))
                    {
                        selectedVesselIndex = Tools.CycleIndex(selectedVesselIndex, -1, vessels.Count);
                        ApplySelectedVesselToSaveInfo();
                    }
                    GUILayout.Space(6f);
                    GUILayout.Label(current.vesselName, cardTitleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Next >", GUILayout.Width(65f)))
                    {
                        selectedVesselIndex = Tools.CycleIndex(selectedVesselIndex, 1, vessels.Count);
                        ApplySelectedVesselToSaveInfo();
                    }
                    if (GUILayout.Button("Refresh", GUILayout.Width(68f)))
                        RefreshVessels();
                }

                if (tel != null)
                {
                    GUILayout.Space(2f);
                    GUILayout.Label(
                        string.Format("{0}   •   Crew Aboard: {1}/{2}", tel.SituationText, tel.CrewCount, tel.CrewCapacity),
                        smallMutedStyle);

                    if (showResourceFill && !string.IsNullOrEmpty(SaveInfo.ResourceName))
                    {
                        double amt = 0;
                        double max = 0;
                        tel.ResourceAmount.TryGetValue(SaveInfo.ResourceName, out amt);
                        tel.ResourceMax.TryGetValue(SaveInfo.ResourceName, out max);
                        string tankText = max > 0.1
                            ? string.Format("Onboard {0}: {1:N0} / {2:N0} units ({3:0.#}% full)", SaveInfo.ResourceName, amt, max, (amt / max) * 100.0)
                            : string.Format("Onboard {0}: No dedicated storage detected (attach or dock tank)", SaveInfo.ResourceName);
                        GUILayout.Label(tankText, max > 0.1 ? statusDraftStyle : statusPendingStyle);
                    }
                }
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
                description = GUILayout.TextArea(description ?? string.Empty, 500, GUILayout.Height(50f));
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
                GUILayout.Label("Objective & Baseline Preview", sectionTitleStyle);
                GUILayout.Label(preview.Summary ?? string.Empty, mutedLabelStyle);
                GUILayout.Space(4f);
                GUILayout.Label(
                    string.Format(
                        "Baseline ({0:0.##}x mult, {1:0.##}x body):  Advance +${2:N0}  |  Completion +${3:N0}  |  Failure -${4:N0}  |  Rep {5}",
                        payoutMult, bodyWeight, estAdvance, estCompletion, estFailure, preview.RepRange ?? "-"),
                    smallMutedStyle);
            }

            GUILayout.Space(4f);

            Contract existing = def.FindExistingContract();
            if (existing != null)
            {
                if (existing.ContractState == Contract.State.Offered)
                {
                    GUILayout.Label("An offer for this contract type is currently available in Mission Control.", mutedLabelStyle);
                    if (GUILayout.Button("Withdraw Offer from Mission Control", GUILayout.Height(30f)))
                    {
                        existing.Withdraw();
                        def.SetPending?.Invoke(false);
                        GameEvents.Contract.onContractsListChanged.Fire();
                        bidStatusMessage = "Withdrew Mission Control offer — ready for new agency bids.";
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
                    BodySelection.CloseIfOpen();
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
