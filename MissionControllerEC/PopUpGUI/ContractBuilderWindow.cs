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
    internal partial class ContractBuilderWindow : MonoBehaviour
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
            public int NonTouristCrewCount;
            public int CrewCapacity;
            public readonly Dictionary<string, double> ResourceAmount = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, double> ResourceMax = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        }

        private sealed class OrbitingVesselTarget
        {
            public uint PersistentId;
            public string Name;
            public CelestialBody Body;
            public VesselType Type;
            public double OrbitAltMeters;
            public double InclinationDeg;
            public double ExactInclinationDeg;
            public double Eccentricity;
        }

        private const float WindowWidth = 940f;
        private const float WindowHeight = 800f;
        private const int WindowId = 48291736;
        // Bug fix — Lesson learned: WindowId + 1 (48291737) collided with SatelliteCoreWindow in Flight;
        // assign a dedicated ID for the standalone Career Finance Ledger window.
        private const int LedgerWindowId = 48291799;
        private const int MaxTourists = 6;
        private const double SecondsPerKerbinDay = 21600.0;
        private const double SecondsPerKerbinMonth = 648000.0;

        private static float EffectiveWindowWidth => Math.Min(WindowWidth, Math.Max(760f, Screen.width - 40f));
        private static float EffectiveWindowHeight => Math.Min(WindowHeight, Math.Max(620f, Screen.height - 40f));
        private static float EffectiveLedgerWidth => Math.Min(1040f, Math.Max(780f, Screen.width - 40f));
        private static float EffectiveLedgerHeight => Math.Min(680f, Math.Max(520f, Screen.height - 40f));

        private static ContractBuilderWindow instance;
        private static Rect windowRect = new Rect(
            Math.Max(20f, (Screen.width - WindowWidth) * 0.5f),
            Math.Max(20f, (Screen.height - WindowHeight) * 0.5f),
            WindowWidth,
            WindowHeight);
        private static Rect ledgerRect = new Rect(
            Math.Max(20f, (Screen.width - 1040f) * 0.5f),
            Math.Max(20f, (Screen.height - 680f) * 0.5f),
            1040f,
            680f);
        private static int activeTabIndex;
        private static int lastContractTabIndex;
        private static bool showLedgerWindow;
        private static bool showUiStyleWindow;
        private bool showFlightFilters;

        private ToolbarControl toolbarButton;
        private readonly RecoveryHistoryUI historyUI = new RecoveryHistoryUI();
        private readonly Settings settings = new Settings("../Config.cfg");
        private readonly List<SupplyVesselList> vessels = new List<SupplyVesselList>();
        private readonly List<OrbitingVesselTarget> orbitingTargets = new List<OrbitingVesselTarget>();
        private readonly Dictionary<string, VesselTelemetry> vesselTelemetry = new Dictionary<string, VesselTelemetry>(StringComparer.Ordinal);
        private int selectedVesselIndex;
        private int selectedResourceIndex;
        private string comSatAltInput = string.Empty;
        private string supplyAmountInput = string.Empty;
        private string modularAltInput = string.Empty;
        private bool latchedStationExpandMode;
        private bool latchedStationHasDelta;
        private bool latchedStationHasTarget;
        private string pendingTooltip = string.Empty;
        private string modularPresetName = "My Preset";
        private List<ModularMissionPresetStore.PresetEntry> modularPresets;
        private int modularPresetIdx;
        private int modularDockVesselIdx;
        private int modularEvaVesselIdx;
        private int modularEvaPartIdx;
        private int modularPhaseAnchorIdx;
        private int comSatPhaseAnchorIdx;
        private bool showModularGuide;
        private bool showPinnedSummaryDetails;
        private string modularPresetStatus = string.Empty;
        private string filterSearchText = string.Empty;
        private string filterStatusMessage = string.Empty;
        private string bidStatusMessage = string.Empty;
        private FilterGroupScope filterScope = FilterGroupScope.All;
        private Vector2 bodyScrollPos;
        private Vector2 addonBtnScrollPos;
        private float windowOpenedAt;

        private bool stylesInitialized;
        private MceUiTheme lastStyleTheme;
        private ContractBuilderIconSet dossierIcons;
        private readonly List<Texture2D> ownedStyleTextures = new List<Texture2D>();
        private Texture2D windowBgTex;
        private Texture2D boxBgTex;
        private Texture2D selectedBoxTex;
        private Texture2D headerBgTex;
        private Texture2D subtleCardTex;
        private Texture2D btnNormalTex;
        private Texture2D btnHoverTex;
        private Texture2D btnActiveTex;
        private Texture2D ctaNormalTex;
        private Texture2D ctaHoverTex;
        private Texture2D closeNormalTex;
        private Texture2D closeHoverTex;
        private Texture2D fieldBgTex;
        private Texture2D pillReadyTex;
        private Texture2D pillActiveTex;
        private Texture2D pillWarnTex;
        private GUIStyle windowStyle;
        private GUIStyle windowTitleBarStyle;
        private GUIStyle boxStyle;
        private GUIStyle selectedBoxStyle;
        private GUIStyle subtleCardStyle;
        private GUIStyle headerBoxStyle;
        private GUIStyle mastheadTitleStyle;
        private GUIStyle breadcrumbStyle;
        private GUIStyle sectionTitleStyle;
        private GUIStyle goldHeaderStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle cardGreenTitleStyle;
        private GUIStyle smallMutedStyle;
        private GUIStyle mutedLabelStyle;
        private GUIStyle valueLabelStyle;
        private GUIStyle statusPendingStyle;
        private GUIStyle statusActiveStyle;
        private GUIStyle statusDraftStyle;
        private GUIStyle warningStyle;
        private GUIStyle buttonStyle;
        private GUIStyle templateTabBtnStyle;
        private GUIStyle mastheadBtnStyle;
        private GUIStyle activeToggleBtnStyle;
        private GUIStyle activeTabBtnStyle;
        private GUIStyle primaryActionBtnStyle;
        private GUIStyle closeXBtnStyle;
        private GUIStyle disabledMastheadBtnStyle;
        private GUIStyle textFieldStyle;
        private GUIStyle textAreaStyle;
        private GUIStyle statusPillReadyStyle;
        private GUIStyle statusPillActiveStyle;
        private GUIStyle statusPillWarnStyle;

        private GUIStyle BtnStyle => buttonStyle ?? GUI.skin.button;
        private GUIStyle FieldStyle => textFieldStyle ?? GUI.skin.textField;
        private GUIStyle AreaStyle => textAreaStyle ?? GUI.skin.textArea;

        internal static bool IsOpen => instance != null;
        internal static bool HasTrackedVessels => instance != null && instance.vessels.Count > 0;
        internal static string DefaultResourceFallback => instance != null ? instance.GetDefaultResourceName() : "LiquidFuel";

        internal static void Open(ToolbarControl toolbarBtn)
        {
            if (HighLogic.LoadedScene != GameScenes.SPACECENTER && HighLogic.LoadedScene != GameScenes.FLIGHT)
                return;

            float w = EffectiveWindowWidth;
            float h = EffectiveWindowHeight;
            windowRect.width = w;
            windowRect.height = h;
            windowRect.x = Mathf.Clamp(windowRect.x, 10f, Math.Max(10f, Screen.width - w - 10f));
            windowRect.y = Mathf.Clamp(windowRect.y, 10f, Math.Max(10f, Screen.height - h - 10f));

            if (instance != null)
            {
                instance.toolbarButton = toolbarBtn;
                instance.RefreshState();
                return;
            }

            GameObject host = new GameObject("MCE_ContractBuilderWindow");
            instance = host.AddComponent<ContractBuilderWindow>();
            instance.toolbarButton = toolbarBtn;
            instance.showFlightFilters = false;
            instance.InitializeData();
        }

        internal static void Close()
        {
            BodySelection.CloseIfOpen();
            ContractBidWindow.Close();
            showLedgerWindow = false;
            showUiStyleWindow = false;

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
            windowOpenedAt = Time.unscaledTime;
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            historyUI.DestroyTextures();
            DisposeStyleResources();
            MceUiThemeKit.Dispose();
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

            // Bug fix — Lesson learned: Opening the read-only Flight Command window must not mutate
            // Space Center builder defaults, target vessel selections, or resource selections in SaveInfo.
            if (HighLogic.LoadedSceneIsFlight)
            {
                RefreshVessels();
                SyncNumericTextFields();
                return;
            }

            CustomContractRegistry.EnsureAllDefaults(GetDefaultResourceName());

            RefreshVessels();
            SyncResourceIndex();
            SyncNumericTextFields();
        }

        private void RefreshState()
        {
            RefreshVessels();
            if (!HighLogic.LoadedSceneIsFlight)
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
            orbitingTargets.Clear();
            vesselTelemetry.Clear();

            if (FlightGlobals.Vessels != null)
            {
                foreach (Vessel v in FlightGlobals.Vessels)
                {
                    if (v == null)
                        continue;

                    string cleanName = v.name != null ? v.name.Replace("(unloaded)", "").Trim() : "Unnamed Vessel";
                    if (v.vesselType == VesselType.Station || v.vesselType == VesselType.Base)
                    {
                        string id = v.id.ToString();
                        vessels.Add(new SupplyVesselList(cleanName, id, v.mainBody));
                        vesselTelemetry[id] = CaptureVesselTelemetry(v);
                    }

                    if (v.situation == Vessel.Situations.ORBITING &&
                        (v.vesselType == VesselType.Probe || v.vesselType == VesselType.Relay ||
                         v.vesselType == VesselType.Station || v.vesselType == VesselType.Ship))
                    {
                        double orbAlt = v.orbit != null
                            ? Math.Max(10000.0, Math.Round((v.orbit.ApA + v.orbit.PeA) * 0.5))
                            : 120000.0;
                        double orbInc = v.orbit != null
                            ? Math.Round(Math.Min(90.0, Math.Abs(v.orbit.inclination)))
                            : 0.0;
                        double exactInc = v.orbit != null ? v.orbit.inclination : 0.0;
                        double ecc = v.orbit != null ? v.orbit.eccentricity : 1.0;
                        orbitingTargets.Add(new OrbitingVesselTarget
                        {
                            PersistentId = v.persistentId,
                            Name = cleanName,
                            Body = v.mainBody,
                            Type = v.vesselType,
                            OrbitAltMeters = orbAlt,
                            InclinationDeg = orbInc,
                            ExactInclinationDeg = exactInc,
                            Eccentricity = ecc
                        });
                    }
                }
            }

            if (vessels.Count == 0)
            {
                selectedVesselIndex = 0;
                return;
            }

            string activeId = GetActiveContractTabId();
            string matchId = string.Equals(activeId, "ResourceSupply", StringComparison.Ordinal)
                ? SaveInfo.SupplyVesId
                : (string.Equals(activeId, "SpaceStation", StringComparison.Ordinal)
                    ? SaveInfo.BuildStationTargetVesselId
                    : SaveInfo.crewVesid);
            int foundIdx = vessels.FindIndex(v => v.vesselId == matchId);
            selectedVesselIndex = foundIdx >= 0 ? foundIdx : Math.Min(selectedVesselIndex, vessels.Count - 1);
            if (!HighLogic.LoadedSceneIsFlight)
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
                    if (part.protoModuleCrew != null)
                    {
                        tel.CrewCount += part.protoModuleCrew.Count;
                        for (int c = 0; c < part.protoModuleCrew.Count; c++)
                        {
                            ProtoCrewMember pcm = part.protoModuleCrew[c];
                            if (pcm != null && pcm.type == ProtoCrewMember.KerbalType.Crew)
                                tel.NonTouristCrewCount++;
                        }
                    }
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
                List<ProtoCrewMember> liveCrew = v.GetVesselCrew();
                if (liveCrew != null)
                {
                    for (int c = 0; c < liveCrew.Count; c++)
                    {
                        ProtoCrewMember pcm = liveCrew[c];
                        if (pcm != null && pcm.type == ProtoCrewMember.KerbalType.Crew)
                            tel.NonTouristCrewCount++;
                    }
                }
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

        private static string GetActiveContractTabId()
        {
            IReadOnlyList<CustomContractDefinition> defs = CustomContractRegistry.Definitions;
            return (activeTabIndex >= 0 && activeTabIndex < defs.Count) ? defs[activeTabIndex].Id : string.Empty;
        }

        private void ApplySelectedVesselToSaveInfo()
        {
            if (HighLogic.LoadedSceneIsFlight)
                return;

            if (vessels.Count == 0 || selectedVesselIndex < 0 || selectedVesselIndex >= vessels.Count)
                return;

            SupplyVesselList sel = vessels[selectedVesselIndex];
            int bodyIdx = sel.body != null ? sel.body.flightGlobalsIndex : 1;
            string activeId = GetActiveContractTabId();

            // Bug fix — Lesson learned: scope vessel selection writes to the active builder tab
            // so cycling a target in one tab never overwrites another tab's saved target.
            if (string.Equals(activeId, "CrewTransfer", StringComparison.Ordinal))
            {
                SaveInfo.crewVesName = sel.vesselName;
                SaveInfo.crewVesid = sel.vesselId;
                SaveInfo.crewBodyIDX = bodyIdx;
            }
            else if (string.Equals(activeId, "ResourceSupply", StringComparison.Ordinal))
            {
                SaveInfo.SupplyVesName = sel.vesselName;
                SaveInfo.SupplyVesId = sel.vesselId;
                SaveInfo.SupplyBodyIDX = bodyIdx;
            }
            else if (string.Equals(activeId, "SpaceStation", StringComparison.Ordinal))
            {
                SaveInfo.BuildStationTargetVesselName = sel.vesselName;
                SaveInfo.BuildStationTargetVesselId = sel.vesselId;
                if (SaveInfo.BuildStationExpandMode)
                    SaveInfo.BuildSpaceStationIDX = bodyIdx;
            }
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
            modularAltInput = Math.Round(SaveInfo.ModularAltMeters).ToString("F0");
        }

        private void InitStyles()
        {
            // Rebuild GUIStyles and procedural icon set whenever the active UI theme changes.
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme)
                return;

            DisposeStyleResources();

            stylesInitialized = true;
            lastStyleTheme = theme;
            bool isAi = theme != MceUiTheme.VanillaKspUi;
            GUI.skin = HighLogic.Skin;

            dossierIcons = ContractBuilderIconSet.Create(theme);

            windowBgTex = MakeWindowFrameTex(48);
            headerBgTex = MakeBorderedTex(12, new Color(0.12f, 0.14f, 0.17f, 0.98f), new Color(0.24f, 0.28f, 0.34f, 1f));
            boxBgTex = MakeBorderedTex(12, new Color(0.16f, 0.18f, 0.22f, 0.97f), new Color(0.26f, 0.30f, 0.37f, 1f));
            subtleCardTex = MakeBorderedTex(12, new Color(0.17f, 0.20f, 0.24f, 0.96f), new Color(0.26f, 0.31f, 0.38f, 1f));
            selectedBoxTex = MakeBorderedTex(12, new Color(0.15f, 0.23f, 0.31f, 0.98f), new Color(0.32f, 0.58f, 0.80f, 1f));

            btnNormalTex = MakeBorderedTex(12, new Color(0.24f, 0.28f, 0.34f, 1f), new Color(0.35f, 0.40f, 0.48f, 1f), new Color(0.40f, 0.45f, 0.54f, 1f));
            btnHoverTex = MakeBorderedTex(12, new Color(0.31f, 0.36f, 0.44f, 1f), new Color(0.46f, 0.54f, 0.66f, 1f), new Color(0.52f, 0.60f, 0.72f, 1f));
            btnActiveTex = MakeBorderedTex(12, new Color(0.16f, 0.36f, 0.52f, 1f), new Color(0.34f, 0.68f, 0.94f, 1f), new Color(0.42f, 0.76f, 0.98f, 1f));
            ctaNormalTex = MakeBorderedTex(12, new Color(0.16f, 0.45f, 0.27f, 1f), new Color(0.30f, 0.72f, 0.44f, 1f), new Color(0.38f, 0.82f, 0.52f, 1f));
            ctaHoverTex = MakeBorderedTex(12, new Color(0.21f, 0.55f, 0.33f, 1f), new Color(0.40f, 0.86f, 0.56f, 1f));
            closeNormalTex = MakeBorderedTex(12, new Color(0.52f, 0.16f, 0.16f, 1f), new Color(0.68f, 0.25f, 0.25f, 1f));
            closeHoverTex = MakeBorderedTex(12, new Color(0.68f, 0.22f, 0.22f, 1f), new Color(0.86f, 0.35f, 0.35f, 1f));
            fieldBgTex = MakeBorderedTex(12, new Color(0.09f, 0.11f, 0.14f, 1f), new Color(0.26f, 0.31f, 0.39f, 1f));

            pillReadyTex = MakeBorderedTex(12, new Color(0.14f, 0.42f, 0.24f, 0.96f), new Color(0.32f, 0.74f, 0.45f, 1f));
            pillActiveTex = MakeBorderedTex(12, new Color(0.14f, 0.33f, 0.50f, 0.96f), new Color(0.32f, 0.70f, 0.94f, 1f));
            pillWarnTex = MakeBorderedTex(12, new Color(0.48f, 0.32f, 0.10f, 0.96f), new Color(0.84f, 0.58f, 0.20f, 1f));

            windowStyle = new GUIStyle(GUI.skin.window);
            if (isAi)
            {
                windowStyle.normal.background = windowBgTex;
                windowStyle.onNormal.background = windowBgTex;
                windowStyle.focused.background = windowBgTex;
                windowStyle.onFocused.background = windowBgTex;
                windowStyle.active.background = windowBgTex;
                windowStyle.onActive.background = windowBgTex;
                windowStyle.border = new RectOffset(2, 2, 30, 2);
                windowStyle.padding = new RectOffset(10, 10, 32, 8);
            }

            windowTitleBarStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.95f, 0.78f, 0.34f) }
            };

            boxStyle = new GUIStyle(GUI.skin.box);
            if (isAi)
            {
                boxStyle.normal.background = boxBgTex;
                boxStyle.border = new RectOffset(2, 2, 2, 2);
            }
            boxStyle.padding = new RectOffset(8, 8, 6, 6);

            selectedBoxStyle = new GUIStyle(GUI.skin.box);
            if (isAi)
            {
                selectedBoxStyle.normal.background = selectedBoxTex;
                selectedBoxStyle.border = new RectOffset(2, 2, 2, 2);
            }
            else
            {
                selectedBoxStyle.normal.background = HighLogic.Skin.button.onNormal.background;
            }
            selectedBoxStyle.padding = new RectOffset(9, 9, 6, 6);

            subtleCardStyle = new GUIStyle(GUI.skin.box);
            if (isAi)
            {
                subtleCardStyle.normal.background = subtleCardTex;
                subtleCardStyle.border = new RectOffset(2, 2, 2, 2);
            }
            subtleCardStyle.padding = new RectOffset(9, 9, 6, 6);

            headerBoxStyle = new GUIStyle(GUI.skin.box);
            if (isAi)
            {
                headerBoxStyle.normal.background = headerBgTex;
                headerBoxStyle.border = new RectOffset(2, 2, 2, 2);
            }
            headerBoxStyle.padding = new RectOffset(8, 8, 6, 6);

            buttonStyle = CreateSleekButtonStyle(isAi, btnNormalTex, btnHoverTex, btnActiveTex, Color.white, new RectOffset(8, 8, 4, 4), 12);
            templateTabBtnStyle = CreateSleekButtonStyle(isAi, btnNormalTex, btnHoverTex, btnActiveTex, new Color(0.90f, 0.94f, 0.98f), new RectOffset(7, 7, 3, 3), 11);
            templateTabBtnStyle.imagePosition = ImagePosition.ImageLeft;
            templateTabBtnStyle.wordWrap = false;

            mastheadBtnStyle = CreateSleekButtonStyle(isAi, btnNormalTex, btnHoverTex, btnActiveTex, new Color(0.92f, 0.95f, 1f), new RectOffset(8, 8, 3, 3), 11);
            mastheadBtnStyle.imagePosition = ImagePosition.ImageLeft;
            mastheadBtnStyle.wordWrap = false;

            activeToggleBtnStyle = new GUIStyle(buttonStyle)
            {
                fontStyle = FontStyle.Bold
            };
            if (isAi)
            {
                activeToggleBtnStyle.normal.background = btnActiveTex;
                activeToggleBtnStyle.hover.background = btnActiveTex;
                activeToggleBtnStyle.normal.textColor = new Color(0.55f, 0.95f, 0.68f);
                activeToggleBtnStyle.hover.textColor = new Color(0.65f, 0.98f, 0.76f);
            }
            else
            {
                activeToggleBtnStyle.normal.textColor = new Color(0.45f, 0.95f, 0.6f);
                activeToggleBtnStyle.hover.textColor = new Color(0.45f, 0.95f, 0.6f);
            }

            activeTabBtnStyle = new GUIStyle(templateTabBtnStyle)
            {
                fontStyle = FontStyle.Bold
            };
            if (isAi)
            {
                activeTabBtnStyle.normal.background = btnActiveTex;
                activeTabBtnStyle.hover.background = btnActiveTex;
                activeTabBtnStyle.normal.textColor = new Color(0.52f, 0.95f, 0.66f);
                activeTabBtnStyle.hover.textColor = new Color(0.62f, 0.98f, 0.74f);
            }
            else
            {
                activeTabBtnStyle.normal.textColor = new Color(0.45f, 0.95f, 0.6f);
                activeTabBtnStyle.hover.textColor = new Color(0.45f, 0.95f, 0.6f);
            }

            primaryActionBtnStyle = CreateSleekButtonStyle(isAi, ctaNormalTex, ctaHoverTex, ctaHoverTex, Color.white, new RectOffset(10, 10, 4, 4), 12);
            primaryActionBtnStyle.fontStyle = FontStyle.Bold;
            if (!isAi)
            {
                primaryActionBtnStyle.normal.textColor = new Color(0.50f, 0.98f, 0.62f);
                primaryActionBtnStyle.hover.textColor = new Color(0.65f, 1f, 0.75f);
            }

            closeXBtnStyle = CreateSleekButtonStyle(isAi, closeNormalTex, closeHoverTex, closeHoverTex, Color.white, new RectOffset(4, 4, 2, 2), 12);
            closeXBtnStyle.fontStyle = FontStyle.Bold;

            Color mutedBtnText = new Color(0.60f, 0.65f, 0.72f, 0.85f);
            disabledMastheadBtnStyle = new GUIStyle(mastheadBtnStyle)
            {
                normal = { textColor = mutedBtnText },
                hover = { textColor = new Color(0.75f, 0.80f, 0.86f, 0.95f) },
                active = { textColor = mutedBtnText }
            };

            textFieldStyle = new GUIStyle(GUI.skin.textField);
            textAreaStyle = new GUIStyle(GUI.skin.textArea);
            if (isAi)
            {
                textFieldStyle.normal.background = fieldBgTex;
                textFieldStyle.focused.background = fieldBgTex;
                textFieldStyle.border = new RectOffset(2, 2, 2, 2);
                textFieldStyle.normal.textColor = new Color(0.94f, 0.96f, 0.99f);
                textFieldStyle.focused.textColor = Color.white;

                textAreaStyle.normal.background = fieldBgTex;
                textAreaStyle.focused.background = fieldBgTex;
                textAreaStyle.border = new RectOffset(2, 2, 2, 2);
                textAreaStyle.normal.textColor = new Color(0.92f, 0.95f, 0.98f);
                textAreaStyle.focused.textColor = Color.white;
            }

            statusPillReadyStyle = CreatePillStyle(pillReadyTex, new Color(0.86f, 1f, 0.90f));
            statusPillActiveStyle = CreatePillStyle(pillActiveTex, new Color(0.86f, 0.95f, 1f));
            statusPillWarnStyle = CreatePillStyle(pillWarnTex, new Color(1f, 0.92f, 0.75f));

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
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.78f, 0.34f) }
            };

            goldHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.78f, 0.34f) }
            };

            cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            cardGreenTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.55f, 0.92f, 0.62f) }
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
                wordWrap = true,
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
        }

        private GUIStyle CreateSleekButtonStyle(bool useCustomTex, Texture2D normal, Texture2D hover, Texture2D active, Color textCol, RectOffset padding, int fontSize)
        {
            GUIStyle style = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize,
                padding = padding,
                alignment = TextAnchor.MiddleCenter
            };
            if (useCustomTex)
            {
                style.normal.background = normal;
                style.hover.background = hover;
                style.active.background = active;
                style.onNormal.background = active;
                style.onHover.background = active;
                style.border = new RectOffset(2, 2, 2, 2);
                style.normal.textColor = textCol;
                style.hover.textColor = Color.white;
                style.active.textColor = Color.white;
            }
            return style;
        }

        private static GUIStyle CreatePillStyle(Texture2D bg, Color textCol)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 2, 2),
                border = new RectOffset(2, 2, 2, 2),
                normal = { background = bg, textColor = textCol }
            };
        }

        // Builds a 9-slice window frame with a darker 28px top title-bar strip and subtle slate body.
        private Texture2D MakeWindowFrameTex(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color outerBorder = new Color(0.34f, 0.37f, 0.43f, 1f);
            Color topHighlight = new Color(0.44f, 0.48f, 0.54f, 1f);
            Color titleBarFill = new Color(0.12f, 0.14f, 0.16f, 0.99f);
            Color titleDivider = new Color(0.24f, 0.27f, 0.32f, 1f);
            Color bodyFill = new Color(0.20f, 0.22f, 0.26f, 0.98f);

            const int titleBarPx = 28;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int fromTop = (size - 1) - y;
                for (int x = 0; x < size; x++)
                {
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                        pixels[y * size + x] = outerBorder;
                    else if (fromTop == 1)
                        pixels[y * size + x] = topHighlight;
                    else if (fromTop < titleBarPx)
                        pixels[y * size + x] = titleBarFill;
                    else if (fromTop == titleBarPx)
                        pixels[y * size + x] = titleDivider;
                    else
                        pixels[y * size + x] = bodyFill;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            ownedStyleTextures.Add(tex);
            return tex;
        }

        private Texture2D MakeBorderedTex(int size, Color fill, Color border, Color? topHighlight = null)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    if (isBorder)
                        pixels[y * size + x] = border;
                    else if (topHighlight.HasValue && y == size - 2)
                        pixels[y * size + x] = topHighlight.Value;
                    else
                        pixels[y * size + x] = fill;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            ownedStyleTextures.Add(tex);
            return tex;
        }

        private void DisposeStyleResources()
        {
            if (dossierIcons != null)
            {
                dossierIcons.Dispose();
                dossierIcons = null;
            }

            for (int i = 0; i < ownedStyleTextures.Count; i++)
            {
                if (ownedStyleTextures[i] != null)
                    Destroy(ownedStyleTextures[i]);
            }
            ownedStyleTextures.Clear();

            windowBgTex = null;
            boxBgTex = null;
            selectedBoxTex = null;
            headerBgTex = null;
            subtleCardTex = null;
            btnNormalTex = null;
            btnHoverTex = null;
            btnActiveTex = null;
            ctaNormalTex = null;
            ctaHoverTex = null;
            closeNormalTex = null;
            closeHoverTex = null;
            fieldBgTex = null;
            pillReadyTex = null;
            pillActiveTex = null;
            pillWarnTex = null;
            stylesInitialized = false;
        }

        private void OnGUI()
        {
            if (ContractBidWindow.IsOpen)
                return;

            GUI.skin = HighLogic.Skin;
            InitStyles();
            MceUiThemeKit.BeginTooltipPass(ref pendingTooltip);
            bool isAi = ContractBuilderVisuals.CurrentUiTheme != MceUiTheme.VanillaKspUi;

            if (showLedgerWindow)
            {
                float lw = EffectiveLedgerWidth;
                float lh = EffectiveLedgerHeight;
                ledgerRect.width = lw;
                ledgerRect.height = lh;
                ledgerRect.x = Mathf.Clamp(ledgerRect.x, 10f, Math.Max(10f, Screen.width - lw - 10f));
                ledgerRect.y = Mathf.Clamp(ledgerRect.y, 10f, Math.Max(10f, Screen.height - lh - 10f));
                ledgerRect = ClickThruBlocker.GUILayoutWindow(
                    LedgerWindowId,
                    ledgerRect,
                    DrawLedgerWindow,
                    isAi ? string.Empty : "Mission Controller \u2014 Career Finance Ledger",
                    windowStyle,
                    GUILayout.Width(lw),
                    GUILayout.Height(lh));
                MceUiThemeKit.DrawFloatingTooltip(pendingTooltip, LedgerWindowId);
                return;
            }

            if (showUiStyleWindow)
            {
                float styleW = EffectiveWindowWidth;
                float styleH = EffectiveWindowHeight;
                windowRect = ClickThruBlocker.GUILayoutWindow(
                    WindowId,
                    windowRect,
                    DrawUiStyleWindow,
                    isAi ? string.Empty : "Mission Controller \u2014 UI Style",
                    windowStyle,
                    GUILayout.Width(styleW),
                    GUILayout.Height(styleH));
                MceUiThemeKit.DrawFloatingTooltip(pendingTooltip, WindowId);
                return;
            }

            bool isFlight = HighLogic.LoadedSceneIsFlight;
            string mainTitle = isFlight
                ? "Mission Controller \u2014 Flight Command & Active Contracts (Read-Only)"
                : "Mission Controller \u2014 Custom Mission Dossier";

            float w = EffectiveWindowWidth;
            float h = EffectiveWindowHeight;
            windowRect.width = w;
            windowRect.height = h;
            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                isAi ? string.Empty : mainTitle,
                windowStyle,
                GUILayout.Width(w),
                GUILayout.Height(h));
            MceUiThemeKit.DrawFloatingTooltip(pendingTooltip, WindowId);
        }

        private void DrawTitleBarOverlay(Rect rect, string title, Action onClose)
        {
            if (ContractBuilderVisuals.CurrentUiTheme != MceUiTheme.VanillaKspUi)
                GUI.Label(new Rect(12f, 4f, Math.Max(120f, rect.width - 50f), 20f), title, windowTitleBarStyle);

            if (GUI.Button(new Rect(rect.width - 28f, 4f, 22f, 20f), "X", closeXBtnStyle))
                onClose?.Invoke();
        }

        private void DrawLedgerWindow(int id)
        {
            Color prevColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
            {
                using (new GUILayout.VerticalScope(headerBoxStyle))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        DrawInlineIcon(historyUI.GetMastheadIcon(), 20f);
                        GUILayout.Space(8f);
                        using (new GUILayout.VerticalScope())
                        {
                            GUILayout.Label("CAREER FINANCE & RECOVERY LEDGER", mastheadTitleStyle);
                            GUILayout.Label("Combined Stage Recovery refunds, launch costs, and registered Add-On P&L", breadcrumbStyle);
                        }
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("<- Back to Contracts", BtnStyle, GUILayout.Width(160f), GUILayout.Height(26f)))
                            showLedgerWindow = false;
                    }
                }
                MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));

                GUILayout.Space(6f);
                historyUI.Draw(0f, Math.Max(420f, ledgerRect.width - 36f), () =>
                {
                    showLedgerWindow = false;
                    Close();
                });
            }

            GUI.color = prevColor;
            DrawTitleBarOverlay(ledgerRect, "Mission Controller \u2014 Career Finance Ledger", () =>
            {
                showLedgerWindow = false;
                Close();
            });
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawUiStyleWindow(int id)
        {
            Color prevColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(headerBoxStyle))
                {
                    GUILayout.Label("Mission Controller \u2014 Choose UI Style", mastheadTitleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Contracts", BtnStyle, GUILayout.Width(160f), GUILayout.Height(26f)))
                        showUiStyleWindow = false;
                }

                GUILayout.Space(8f);
                ContractBuilderVisuals.DrawUiThemeSelector(boxStyle, sectionTitleStyle, mutedLabelStyle, activeToggleBtnStyle);
            }

            GUI.color = prevColor;
            DrawTitleBarOverlay(windowRect, "Mission Controller \u2014 Choose UI Style", () =>
            {
                showUiStyleWindow = false;
                Close();
            });
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawWindow(int id)
        {
            bool isFlight = HighLogic.LoadedSceneIsFlight;
            IReadOnlyList<CustomContractDefinition> defs = CustomContractRegistry.Definitions;
            int filterTabIndex = defs.Count;
            int historyTabIndex = filterTabIndex + 1;
            if (activeTabIndex < 0 || activeTabIndex > historyTabIndex)
                activeTabIndex = 0;

            Color prevColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
            {
                DrawMasthead(defs, filterTabIndex, historyTabIndex);
                MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));
                GUILayout.Space(4f);

                if (isFlight)
                {
                    if (showFlightFilters)
                    {
                        bodyScrollPos = GUILayout.BeginScrollView(bodyScrollPos, GUILayout.ExpandHeight(true));
                        DrawContractFiltersTab();
                        GUILayout.EndScrollView();
                    }
                    else
                    {
                        DrawActiveContractsReaderView();
                    }
                }
                else
                {
                    DrawTemplateTabBar(defs, filterTabIndex);
                    GUILayout.Space(4f);

                    if (activeTabIndex == historyTabIndex)
                    {
                        float ledgerH = Mathf.Max(320f, windowRect.height - 230f);
                        historyUI.Draw(ledgerH, windowRect.width - 36f);
                    }
                    else if (activeTabIndex == filterTabIndex)
                    {
                        bodyScrollPos = GUILayout.BeginScrollView(bodyScrollPos, GUILayout.ExpandHeight(true));
                        DrawContractFiltersTab();
                        GUILayout.EndScrollView();
                    }
                    else
                    {
                        CustomContractDefinition activeDef = defs[activeTabIndex];
                        DrawStatusCard(activeDef);
                        GUILayout.Space(4f);

                        bodyScrollPos = GUILayout.BeginScrollView(bodyScrollPos, GUILayout.ExpandHeight(true));
                        activeDef.DrawConfigUI?.Invoke(this);
                        GUILayout.EndScrollView();

                        GUILayout.Space(4f);
                        DrawPreviewAndSolicit(activeDef);
                    }
                }

                GUILayout.Space(4f);
                DrawFooter();
            }

            GUI.color = prevColor;
            string overlayTitle = isFlight
                ? "Mission Controller \u2014 Flight Command & Active Contracts (Read-Only)"
                : "Mission Controller \u2014 Custom Mission Dossier";
            DrawTitleBarOverlay(windowRect, overlayTitle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawMasthead(IReadOnlyList<CustomContractDefinition> defs, int filterTabIndex, int historyTabIndex)
        {
            bool isFlight = HighLogic.LoadedSceneIsFlight;

            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D emblem = ContractBuilderVisuals.GetMceEmblem();
                    Rect emblemSlot = GUILayoutUtility.GetRect(32f, 32f, GUILayout.Width(32f), GUILayout.Height(32f));
                    if (emblem != null)
                        GUI.DrawTexture(emblemSlot, emblem, ScaleMode.ScaleToFit);

                    GUILayout.Space(8f);

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label(
                            isFlight
                                ? "MALKUTH MISSION DIRECTORATE \u2014 FLIGHT OPERATIONS"
                                : "MALKUTH MISSION DIRECTORATE \u2014 CUSTOM CONTRACT DESIGNER",
                            mastheadTitleStyle);
                        string stepText = isFlight
                            ? (showFlightFilters
                                ? "Active View: All-Mod Contract Filters (Live Control of Mission Control Pool)"
                                : "Active View: Read-Only Contracts, Finance Ledger & Add-On Modules")
                            : (activeTabIndex == filterTabIndex
                                ? "Active View: All-Mod Contract Filters (Live Control of Mission Control Pool)"
                                : (activeTabIndex == historyTabIndex
                                    ? "Active View: Stage Recovery History Ledger (Career Persistent)"
                                    : "Workflow:  1. Choose Mission Type   >>   2. Configure Parameters   >>   3. Request Agency Bids"));
                        GUILayout.Label(stepText, breadcrumbStyle);
                    }

                    GUILayout.FlexibleSpace();

                    if (isFlight)
                    {
                        DrawMastheadButton(
                            "Contracts",
                            dossierIcons != null ? dossierIcons.GetMastheadIcon("Contracts") : null,
                            !showFlightFilters && !showLedgerWindow,
                            92f,
                            () => { showFlightFilters = false; });

                        GUILayout.Space(4f);
                    }

                    DrawMastheadButton(
                        "Filters",
                        dossierIcons != null ? dossierIcons.GetMastheadIcon("Filters") : null,
                        isFlight ? showFlightFilters : activeTabIndex == filterTabIndex,
                        84f,
                        () =>
                        {
                            if (isFlight)
                            {
                                showFlightFilters = !showFlightFilters;
                            }
                            else
                            {
                                int target = activeTabIndex == filterTabIndex ? lastContractTabIndex : filterTabIndex;
                                SelectTab(target, defs, filterTabIndex);
                            }
                        });

                    GUILayout.Space(4f);

                    DrawMastheadButton(
                        "Ledger",
                        dossierIcons != null ? dossierIcons.GetMastheadIcon("Ledger") : null,
                        showLedgerWindow,
                        84f,
                        () =>
                        {
                            BodySelection.CloseIfOpen();
                            ContractBidWindow.Close();
                            showLedgerWindow = true;
                        });

                    GUILayout.Space(4f);

                    DrawMastheadButton(
                        "What's New",
                        dossierIcons != null ? dossierIcons.GetMastheadIcon("WhatsNew") : null,
                        false,
                        104f,
                        () =>
                        {
                            BodySelection.CloseIfOpen();
                            ContractBidWindow.Close();
                            PopUpGUI.WhatsNewWindow.Open();
                        });

                    IReadOnlyList<MC3MenuButton> extButtons = MC3Api.GetRegisteredMenuButtons();
                    if (extButtons.Count == 1)
                    {
                        GUILayout.Space(4f);
                        DrawExternalMastheadButton(extButtons[0]);
                    }
                    else if (extButtons.Count == 0)
                    {
                        GUILayout.Space(4f);
                        DrawExternalPlaceholderButton();
                    }
                }

                IReadOnlyList<MC3MenuButton> extraRowButtons = MC3Api.GetRegisteredMenuButtons();
                if (extraRowButtons.Count > 1)
                {
                    GUILayout.Space(4f);
                    DrawWrappedExternalMastheadRow(extraRowButtons, EffectiveWindowWidth - 40f);
                }
            }
        }

        private void DrawWrappedExternalMastheadRow(IReadOnlyList<MC3MenuButton> buttons, float availableWidth)
        {
            const float prefixLabelW = 62f;
            float rowBudget = Math.Max(260f, availableWidth - 16f);

            List<List<MC3MenuButton>> rows = new List<List<MC3MenuButton>>();
            List<MC3MenuButton> currentRow = new List<MC3MenuButton>();
            float usedW = prefixLabelW + 6f;

            for (int i = 0; i < buttons.Count; i++)
            {
                MC3MenuButton btn = buttons[i];
                if (btn == null) continue;
                string label = string.IsNullOrEmpty(btn.Label) ? btn.Id : btn.Label;
                float iconExtra = btn.Icon != null ? 24f : 0f;
                float estWidth = Math.Max(92f, 18f + iconExtra + label.Length * 7.2f);
                float needed = estWidth + 6f;

                if (currentRow.Count > 0 && usedW + needed > rowBudget)
                {
                    rows.Add(currentRow);
                    currentRow = new List<MC3MenuButton>();
                    usedW = 0f;
                }
                currentRow.Add(btn);
                usedW += needed;
            }
            if (currentRow.Count > 0)
                rows.Add(currentRow);

            bool useScroll = rows.Count > 3;
            if (useScroll)
                addonBtnScrollPos = GUILayout.BeginScrollView(addonBtnScrollPos, GUILayout.Height(90f));

            for (int r = 0; r < rows.Count; r++)
            {
                using (new GUILayout.HorizontalScope())
                {
                    if (r == 0)
                        GUILayout.Label("Add-Ons:", smallMutedStyle, GUILayout.Width(prefixLabelW));

                    List<MC3MenuButton> row = rows[r];
                    for (int c = 0; c < row.Count; c++)
                    {
                        if (c > 0) GUILayout.Space(6f);
                        DrawExternalMastheadButton(row[c]);
                    }
                    GUILayout.FlexibleSpace();
                }
                if (r < rows.Count - 1)
                    GUILayout.Space(3f);
            }

            if (useScroll)
                GUILayout.EndScrollView();
        }

        private void DrawExternalPlaceholderButton()
        {
            Texture2D icon = dossierIcons != null ? dossierIcons.GetMastheadIcon("AddOns") : null;
            const string tooltip = "Expansion slot \u2014 install an MC3 add-on mod (such as Mining & Logistics) to enable.";
            GUIContent content = icon != null
                ? new GUIContent(" Add-Ons", icon, tooltip)
                : new GUIContent("Add-Ons", tooltip);

            Color prevColor = GUI.color;
            GUI.color = new Color(0.82f, 0.85f, 0.90f, 0.58f);
            GUILayout.Button(content, disabledMastheadBtnStyle, GUILayout.MinWidth(92f), GUILayout.ExpandWidth(false), GUILayout.Height(28f));
            GUI.color = prevColor;
        }

        private void DrawExternalMastheadButton(MC3MenuButton btn)
        {
            if (btn == null)
                return;

            bool isActive = false;
            if (btn.IsActive != null)
            {
                try { isActive = btn.IsActive(); }
                catch (Exception ex) { Debug.LogWarning("[MC3Api] MenuButton IsActive error (" + btn.Id + "): " + ex.Message); }
            }

            GUIStyle style = isActive ? activeTabBtnStyle : mastheadBtnStyle;
            string label = string.IsNullOrEmpty(btn.Label) ? btn.Id : btn.Label;
            GUIContent content = btn.Icon != null
                ? new GUIContent(" " + label, btn.Icon, btn.Tooltip ?? string.Empty)
                : new GUIContent(label, btn.Tooltip ?? string.Empty);

            if (GUILayout.Button(content, style, GUILayout.MinWidth(88f), GUILayout.ExpandWidth(false), GUILayout.Height(26f)))
            {
                if (btn.OnClick != null)
                {
                    try { btn.OnClick(); }
                    catch (Exception ex) { Debug.LogWarning("[MC3Api] MenuButton OnClick error (" + btn.Id + "): " + ex.Message); }
                }
            }
        }

        private void DrawMastheadButton(string label, Texture2D icon, bool isActive, float minWidth, Action onClick)
        {
            GUIStyle style = isActive ? activeTabBtnStyle : mastheadBtnStyle;
            GUIContent content = icon != null ? new GUIContent(" " + label, icon) : new GUIContent(label);
            if (GUILayout.Button(content, style, GUILayout.MinWidth(minWidth), GUILayout.ExpandWidth(false), GUILayout.Height(28f)))
                onClick?.Invoke();
        }

        // Full-width horizontal template tab bar with procedural 20x20 icons and automatic row wrapping.
        private void DrawTemplateTabBar(IReadOnlyList<CustomContractDefinition> defs, int filterTabIndex)
        {
            float availW = Math.Max(400f, EffectiveWindowWidth - 28f);
            List<List<int>> rows = new List<List<int>>();
            List<int> currentRow = new List<int>();
            float usedW = 0f;

            for (int i = 0; i < defs.Count; i++)
            {
                CustomContractDefinition def = defs[i];
                string tag = GetTemplateTabTag(def);
                string text = def.TabLabel + tag;
                float estW = Math.Max(92f, 20f + 22f + text.Length * 7.0f);
                if (currentRow.Count > 0 && usedW + estW + 4f > availW)
                {
                    rows.Add(currentRow);
                    currentRow = new List<int>();
                    usedW = 0f;
                }
                currentRow.Add(i);
                usedW += estW + 4f;
            }
            if (currentRow.Count > 0)
                rows.Add(currentRow);

            for (int r = 0; r < rows.Count; r++)
            {
                using (new GUILayout.HorizontalScope())
                {
                    List<int> row = rows[r];
                    for (int c = 0; c < row.Count; c++)
                    {
                        int idx = row[c];
                        CustomContractDefinition def = defs[idx];
                        bool isSelected = activeTabIndex == idx;
                        string tag = GetTemplateTabTag(def);
                        Texture2D icon = dossierIcons != null ? dossierIcons.GetTemplateTabIcon(def.Id) : null;
                        GUIContent content = icon != null
                            ? new GUIContent(" " + def.TabLabel + tag, icon)
                            : new GUIContent(def.TabLabel + tag);

                        GUIStyle style = isSelected ? activeTabBtnStyle : templateTabBtnStyle;
                        if (GUILayout.Button(content, style, GUILayout.Height(28f)))
                            SelectTab(idx, defs, filterTabIndex);

                        if (c < row.Count - 1)
                            GUILayout.Space(4f);
                    }
                }
                if (r < rows.Count - 1)
                    GUILayout.Space(3f);
            }
        }

        private static string GetTemplateTabTag(CustomContractDefinition def)
        {
            Contract existing = def.FindExistingContract();
            if (existing != null)
                return existing.ContractState == Contract.State.Active ? " \u25cf" : " \u25cb";
            if (!def.MeetsTechRequirement())
                return " [Lock]";
            return string.Empty;
        }

        private void SelectTab(int index, IReadOnlyList<CustomContractDefinition> defs, int filterTabIndex)
        {
            if (activeTabIndex == index)
                return;

            BodySelection.CloseIfOpen();
            ContractBidWindow.Close();
            showModularGuide = false;
            showPinnedSummaryDetails = false;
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

        private static bool CanShowFlightRevertButton()
        {
            if (!HighLogic.LoadedSceneIsFlight || HighLogic.CurrentGame == null)
                return false;
            if (HighLogic.CurrentGame.Mode != Game.Modes.CAREER && HighLogic.CurrentGame.Mode != Game.Modes.SCIENCE_SANDBOX)
                return false;

            MCE_IntergratedSettings3 mceSettings = HighLogic.CurrentGame.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            bool allowed = mceSettings != null
                ? mceSettings.MCERevertAllow
                : HighLogic.CurrentGame.Mode == Game.Modes.SCIENCE_SANDBOX;

            return allowed && (FlightDriver.CanRevertToPrelaunch || FlightDriver.CanRevertToPostInit);
        }

        private void DrawFooter()
        {
            bool isFlight = HighLogic.LoadedSceneIsFlight;
            int pendingCount = !isFlight ? CustomContractRegistry.CountPendingLegacyOffers() : 0;
            using (new GUILayout.HorizontalScope())
            {
                string hoveredTooltip = GUI.tooltip;
                if (!string.IsNullOrEmpty(hoveredTooltip))
                {
                    GUILayout.Label(hoveredTooltip, smallMutedStyle);
                }
                else if (!string.IsNullOrEmpty(bidStatusMessage))
                {
                    GUILayout.Label(bidStatusMessage, statusPendingStyle);
                }
                else
                {
                    GUILayout.Label(
                        isFlight
                            ? "Flight Operations (Read-Only Contracts) \u2014 New contracts can be designed at Space Center."
                            : "Pick a mission template, customize parameters, then solicit KSP agency bids.",
                        smallMutedStyle);
                }

                if (pendingCount > 0)
                {
                    GUILayout.Space(6f);
                    if (GUILayout.Button("Clear Queued Flags (" + pendingCount + ")", BtnStyle, GUILayout.Width(175f), GUILayout.Height(24f)))
                        CustomContractRegistry.ClearAllPendingLegacyOffers();
                }

                GUILayout.FlexibleSpace();

                if (CanShowFlightRevertButton())
                {
                    Texture2D revertTex = dossierIcons != null ? dossierIcons.GetMastheadIcon("Revert") : null;
                    string revertTip = "Open the paid simulation rollback quote window to revert to Launch or VAB/SPH.";
                    GUIContent revertContent = revertTex != null
                        ? new GUIContent(" Revert Quote...", revertTex, revertTip)
                        : new GUIContent("Revert Quote...", revertTip);
                    if (GUILayout.Button(revertContent, BtnStyle, GUILayout.Width(122f), GUILayout.Height(24f)))
                        RevertWindow.Open(null);
                    GUILayout.Space(6f);
                }

                if (GUILayout.Button("UI Style...", BtnStyle, GUILayout.Width(90f), GUILayout.Height(24f)))
                {
                    BodySelection.CloseIfOpen();
                    ContractBidWindow.Close();
                    showUiStyleWindow = true;
                }

                GUILayout.Space(6f);

                if (GUILayout.Button("Close", BtnStyle, GUILayout.Width(80f), GUILayout.Height(24f)))
                    Close();
            }
        }


        #region Tab Field Editors

        internal void DrawComSatFields()
        {
            CelestialBody body = Tools.GetSafeBody(SaveInfo.comSatBodyName);
            double minOrbit = (body != null ? body.atmosphereDepth : 70000) + 1000;
            SaveInfo.comSatmaxOrbital = Math.Max(minOrbit, SaveInfo.comSatmaxOrbital);

            // MC3-REVIEW: (Lesson Learned / Dev Find) Quick presets must scale to the selected body's
            // atmosphere, SOI, and synchronous orbit instead of using hardcoded Kerbin labels/altitudes.
            string bodyName = body != null ? body.bodyName : "Target";
            string lowOrbitCode = "L" + (!string.IsNullOrEmpty(bodyName) ? char.ToUpperInvariant(bodyName[0]) : 'K') + "O";
            double maxSafeOrbit = (body != null && !double.IsInfinity(body.sphereOfInfluence) && body.sphereOfInfluence > body.Radius)
                ? Math.Max(minOrbit, (body.sphereOfInfluence - body.Radius) * 0.85)
                : minOrbit + 5000000;

            double lowAlt = body != null && !body.atmosphere
                ? Math.Min(maxSafeOrbit, Math.Max(minOrbit + 19000, Math.Round(body.Radius * 0.15 / 1000.0) * 1000.0))
                : Math.Min(maxSafeOrbit, minOrbit + 49000);

            double highAlt = Math.Min(maxSafeOrbit, Math.Max(lowAlt * 4.0, minOrbit + 500000));
            string highLabel = "High Orbit";
            if (body != null && body.rotates && body.rotationPeriod > 0 && body.gravParameter > 0)
            {
                double syncRadius = Math.Pow(body.gravParameter * body.rotationPeriod * body.rotationPeriod / (4.0 * Math.PI * Math.PI), 1.0 / 3.0);
                double syncAlt = syncRadius - body.Radius;
                if (syncAlt >= minOrbit && syncAlt <= maxSafeOrbit)
                {
                    highAlt = Math.Round(syncAlt / 1000.0) * 1000.0;
                    highLabel = "High Sync";
                }
            }

            double polarAlt = Math.Min(maxSafeOrbit, lowAlt + 80000);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(92f));
                    if (GUILayout.Button(string.Format("{0} Relay ({1})", lowOrbitCode, FormatPresetKm(lowAlt)), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                        ApplyComSatPreset(lowAlt, 0, bodyName + " Equatorial Relay");
                    GUILayout.Space(4f);
                    if (GUILayout.Button(string.Format("{0} ({1})", highLabel, FormatPresetKm(highAlt)), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                        ApplyComSatPreset(highAlt, 0, bodyName + " High ComSat");
                    GUILayout.Space(4f);
                    if (GUILayout.Button(string.Format("Polar ({0}, 90\u00b0)", FormatPresetKm(polarAlt)), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                        ApplyComSatPreset(polarAlt, 90, bodyName + " Polar Relay");
                    GUILayout.FlexibleSpace();
                }
            }

            using (new GUILayout.HorizontalScope())
            {
                using (new GUILayout.VerticalScope(boxStyle, GUILayout.Width(425f)))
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
                }

                GUILayout.Space(6f);

                using (new GUILayout.VerticalScope(boxStyle, GUILayout.ExpandWidth(true)))
                {
                    GUILayout.Label("Orbital Parameters", sectionTitleStyle);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Apoapsis (m):", mutedLabelStyle, GUILayout.Width(92f));
                        string edited = GUILayout.TextField(comSatAltInput, FieldStyle, GUILayout.Width(96f));
                        if (edited != comSatAltInput)
                        {
                            comSatAltInput = edited;
                            double parsed;
                            if (double.TryParse(edited, out parsed) && !double.IsNaN(parsed) && !double.IsInfinity(parsed))
                                SaveInfo.comSatmaxOrbital = Math.Max(minOrbit, parsed);
                        }
                        if (GUILayout.Button("Low", BtnStyle, GUILayout.Width(48f), GUILayout.Height(22f)))
                        {
                            SaveInfo.comSatmaxOrbital = minOrbit + 29000;
                            SyncNumericTextFields();
                        }
                        if (GUILayout.Button("High", BtnStyle, GUILayout.Width(48f), GUILayout.Height(22f)))
                        {
                            SaveInfo.comSatmaxOrbital = minOrbit + 249000;
                            SyncNumericTextFields();
                        }
                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(3f);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Adjust:", smallMutedStyle, GUILayout.Width(92f));
                        if (GUILayout.Button("-10 km", BtnStyle, GUILayout.Width(58f), GUILayout.Height(22f))) AdjustComSatAlt(-10000, minOrbit);
                        if (GUILayout.Button("-1 km", BtnStyle, GUILayout.Width(52f), GUILayout.Height(22f))) AdjustComSatAlt(-1000, minOrbit);
                        if (GUILayout.Button("+1 km", BtnStyle, GUILayout.Width(52f), GUILayout.Height(22f))) AdjustComSatAlt(1000, minOrbit);
                        if (GUILayout.Button("+10 km", BtnStyle, GUILayout.Width(58f), GUILayout.Height(22f))) AdjustComSatAlt(10000, minOrbit);
                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Inclination:", mutedLabelStyle, GUILayout.Width(92f));
                        GUILayout.Label(string.Format("{0:0.#}\u00b0", SaveInfo.comSatminOrbital), valueLabelStyle, GUILayout.Width(46f));
                        if (GUILayout.Button("-10\u00b0", BtnStyle, GUILayout.Width(44f), GUILayout.Height(22f))) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital - 10);
                        if (GUILayout.Button("-1\u00b0", BtnStyle, GUILayout.Width(38f), GUILayout.Height(22f))) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital - 1);
                        if (GUILayout.Button("0\u00b0", BtnStyle, GUILayout.Width(36f), GUILayout.Height(22f))) SaveInfo.comSatminOrbital = 0;
                        if (GUILayout.Button("+1\u00b0", BtnStyle, GUILayout.Width(38f), GUILayout.Height(22f))) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital + 1);
                        if (GUILayout.Button("+10\u00b0", BtnStyle, GUILayout.Width(44f), GUILayout.Height(22f))) SaveInfo.comSatminOrbital = ClampInclination(SaveInfo.comSatminOrbital + 10);
                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(2f);
                    GUILayout.Label(string.Format("Target Periapsis: {0:N0} m", Math.Max(minOrbit - 500, SaveInfo.comSatmaxOrbital - 1000)), smallMutedStyle);
                }
            }

            // Optional Constellation Phasing selector for ComSat Network contracts.
            using (new GUILayout.VerticalScope(boxStyle))
            {
                List<OrbitingVesselTarget> comSatAnchors = GetCircularPhaseAnchors(body);
                bool prevComSatPhase = SaveInfo.comSatUsePhase;
                SaveInfo.comSatUsePhase = GUILayout.Toggle(SaveInfo.comSatUsePhase, " Phase to Existing Satellite (Constellation Slot)");
                if (SaveInfo.comSatUsePhase && !prevComSatPhase && comSatAnchors.Count > 0)
                {
                    comSatPhaseAnchorIdx = Mathf.Clamp(comSatPhaseAnchorIdx, 0, comSatAnchors.Count - 1);
                    SyncComSatToPhaseAnchor(comSatAnchors[comSatPhaseAnchorIdx]);
                }

                if (SaveInfo.comSatUsePhase)
                {
                    if (comSatAnchors.Count == 0)
                    {
                        SaveInfo.comSatAnchorPersistentId = 0;
                        SaveInfo.comSatAnchorName = "None Loaded";
                        GUILayout.Label(string.Format("No circular Probe/Relay satellites (ecc <= 0.03) orbiting {0}.", bodyName), warningStyle);
                    }
                    else
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Label("Anchor:", smallMutedStyle, GUILayout.Width(55f));
                            comSatPhaseAnchorIdx = Mathf.Clamp(comSatPhaseAnchorIdx, 0, comSatAnchors.Count - 1);
                            if (GUILayout.Button("<", BtnStyle, GUILayout.Width(28f), GUILayout.Height(22f)))
                            {
                                comSatPhaseAnchorIdx = (comSatPhaseAnchorIdx - 1 + comSatAnchors.Count) % comSatAnchors.Count;
                                SyncComSatToPhaseAnchor(comSatAnchors[comSatPhaseAnchorIdx]);
                            }
                            OrbitingVesselTarget anchor = comSatAnchors[comSatPhaseAnchorIdx];
                            SaveInfo.comSatAnchorPersistentId = anchor.PersistentId;
                            SaveInfo.comSatAnchorName = anchor.Name;
                            GUILayout.Label(string.Format("{0} (~{1:N0} km, {2:0.#}\u00b0)", anchor.Name, anchor.OrbitAltMeters / 1000.0, anchor.ExactInclinationDeg), valueLabelStyle);
                            GUILayout.FlexibleSpace();
                            if (GUILayout.Button(">", BtnStyle, GUILayout.Width(28f), GUILayout.Height(22f)))
                            {
                                comSatPhaseAnchorIdx = (comSatPhaseAnchorIdx + 1) % comSatAnchors.Count;
                                SyncComSatToPhaseAnchor(comSatAnchors[comSatPhaseAnchorIdx]);
                            }
                        }
                        GUILayout.Space(2f);
                        DrawPhaseSpacingPresetsWrapped(ref SaveInfo.comSatPhaseDeg);
                    }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.ComSatContractName,
                ref SaveInfo.SatelliteConDesc);
        }

        private static string FormatPresetKm(double meters)
        {
            double km = Math.Round(meters / 1000.0);
            return km.ToString("N0") + "km";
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
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(92f));
                    if (GUILayout.Button("Orbit Excursion", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.IsOrbitOrLanding = true;
                        SaveInfo.LandingOrbitCrew = 1;
                        SaveInfo.OrbitAllowCivs = false;
                        SaveInfo.LandingOrbitCivilians = 0;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Surface Expedition", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.IsOrbitOrLanding = false;
                        SaveInfo.LandingOrbitCrew = 2;
                        SaveInfo.OrbitAllowCivs = false;
                        SaveInfo.LandingOrbitCivilians = 0;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("VIP Tourist (+2)", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.OrbitAllowCivs = true;
                        SaveInfo.LandingOrbitCrew = 1;
                        SaveInfo.LandingOrbitCivilians = 2;
                    }
                    GUILayout.FlexibleSpace();
                }
            }

            using (new GUILayout.HorizontalScope())
            {
                using (new GUILayout.VerticalScope(boxStyle, GUILayout.Width(425f)))
                {
                    GUILayout.Label("Destination & Profile", sectionTitleStyle);
                    DrawBodySelectorCard(
                        body,
                        SaveInfo.IsOrbitOrLanding,
                        120000,
                        0,
                        idx => { SaveInfo.LandingOrbitIDX = idx; },
                        () => BodySelection.StartBodySelection(() => { }, landingOrbit: true));
                }

                GUILayout.Space(6f);

                using (new GUILayout.VerticalScope(boxStyle, GUILayout.ExpandWidth(true)))
                {
                    GUILayout.Label("Crew & Flight Objective", sectionTitleStyle);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Objective:", mutedLabelStyle, GUILayout.Width(120f));
                        if (GUILayout.Button("Enter Orbit", SaveInfo.IsOrbitOrLanding ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(115f), GUILayout.Height(24f)))
                            SaveInfo.IsOrbitOrLanding = true;
                        GUILayout.Space(4f);
                        if (GUILayout.Button("Land on Surface", !SaveInfo.IsOrbitOrLanding ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(130f), GUILayout.Height(24f)))
                            SaveInfo.IsOrbitOrLanding = false;
                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(4f);
                    int minCrew = (SaveInfo.OrbitAllowCivs && SaveInfo.LandingOrbitCivilians > 0) ? 0 : 1;
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("KSC Crew Required:", mutedLabelStyle, GUILayout.Width(130f));
                        if (GUILayout.Button("-", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                            SaveInfo.LandingOrbitCrew = Math.Max(minCrew, SaveInfo.LandingOrbitCrew - 1);
                        GUILayout.Label(SaveInfo.LandingOrbitCrew.ToString(), valueLabelStyle, GUILayout.Width(32f));
                        if (GUILayout.Button("+", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                            SaveInfo.LandingOrbitCrew++;
                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(3f);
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
                        GUILayout.Space(3f);
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Label("Tourist Count (0-6):", mutedLabelStyle, GUILayout.Width(130f));
                            if (GUILayout.Button("-", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                            {
                                SaveInfo.LandingOrbitCivilians = Math.Max(0, SaveInfo.LandingOrbitCivilians - 1);
                                if (SaveInfo.LandingOrbitCivilians == 0)
                                    SaveInfo.LandingOrbitCrew = Math.Max(1, SaveInfo.LandingOrbitCrew);
                            }
                            GUILayout.Label(SaveInfo.LandingOrbitCivilians.ToString(), valueLabelStyle, GUILayout.Width(32f));
                            if (GUILayout.Button("+", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                                SaveInfo.LandingOrbitCivilians = Math.Min(MaxTourists, SaveInfo.LandingOrbitCivilians + 1);
                            GUILayout.FlexibleSpace();
                        }
                    }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.LandingOrbitName,
                ref SaveInfo.LandingOrbitDesc);
        }

        internal void DrawSpaceStationFields()
        {
            // Bug fix — Lesson learned: latch IMGUI branch booleans on EventType.Layout so
            // Layout and MouseUp passes always emit an identical GUILayout control tree.
            if (Event.current == null || Event.current.type == EventType.Layout)
                latchedStationExpandMode = SaveInfo.BuildStationExpandMode;

            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Station Mode:", sectionTitleStyle, GUILayout.Width(105f));
                    if (GUILayout.Button(new GUIContent("New Station", "Build and launch a brand-new orbital station around the selected world."), !SaveInfo.BuildStationExpandMode ? (activeToggleBtnStyle ?? BtnStyle) : BtnStyle, GUILayout.Width(130f), GUILayout.Height(24f)))
                    {
                        SaveInfo.BuildStationExpandMode = false;
                    }
                    GUILayout.Space(6f);
                    if (GUILayout.Button(new GUIContent("Expand Existing Station (Add-On)", "Attach new crew modules, solar power, fuel tanks, or docking ports to an existing station."), SaveInfo.BuildStationExpandMode ? (activeToggleBtnStyle ?? BtnStyle) : BtnStyle, GUILayout.Width(235f), GUILayout.Height(24f)))
                    {
                        SaveInfo.BuildStationExpandMode = true;
                        RefreshVessels();
                    }
                    GUILayout.FlexibleSpace();
                }
            }

            if (latchedStationExpandMode)
            {
                DrawSpaceStationExpandFields();
                DrawTitleDescSection(
                    ref SaveInfo.BuildSpaceStationName,
                    ref SaveInfo.BuildSpaceStationDesc);
                return;
            }

            CelestialBody body = Tools.GetSafeBody(SaveInfo.BuildSpaceStationIDX);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(92f));
                    if (GUILayout.Button(new GUIContent("4-Crew Outpost", "Set station capacity to 4 crew seats for a compact starter outpost."), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f))) SaveInfo.BuildSpaceStationCrewAmount = 4;
                    GUILayout.Space(4f);
                    if (GUILayout.Button(new GUIContent("8-Crew Research Hub", "Set station capacity to 8 crew seats for an orbital science hub."), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f))) SaveInfo.BuildSpaceStationCrewAmount = 8;
                    GUILayout.Space(4f);
                    if (GUILayout.Button(new GUIContent("12-Crew Gateway", "Set station capacity to 12 crew seats for a heavy deep-space gateway."), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f))) SaveInfo.BuildSpaceStationCrewAmount = 12;
                    GUILayout.FlexibleSpace();
                }
            }

            using (new GUILayout.HorizontalScope())
            {
                using (new GUILayout.VerticalScope(boxStyle, GUILayout.Width(425f)))
                {
                    GUILayout.Label("Station Location", sectionTitleStyle);
                    DrawBodySelectorCard(
                        body,
                        true,
                        150000,
                        12,
                        idx => { SaveInfo.BuildSpaceStationIDX = idx; },
                        () => BodySelection.StartBodySelection(() => { }, buildSpaceStation: true));
                }

                GUILayout.Space(6f);

                using (new GUILayout.VerticalScope(boxStyle, GUILayout.ExpandWidth(true)))
                {
                    GUILayout.Label("Station Capacity & Bonus Scaling", sectionTitleStyle);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Crew Capacity:", mutedLabelStyle, GUILayout.Width(115f));
                        if (GUILayout.Button("-", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                            SaveInfo.BuildSpaceStationCrewAmount = Math.Max(1, SaveInfo.BuildSpaceStationCrewAmount - 1);
                        GUILayout.Label(SaveInfo.BuildSpaceStationCrewAmount.ToString(), valueLabelStyle, GUILayout.Width(32f));
                        if (GUILayout.Button("+", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                            SaveInfo.BuildSpaceStationCrewAmount++;
                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Quick Size:", smallMutedStyle, GUILayout.Width(115f));
                        if (GUILayout.Button(new GUIContent("2", "Set minimum station crew capacity to 2."), BtnStyle, GUILayout.Width(36f), GUILayout.Height(22f))) SaveInfo.BuildSpaceStationCrewAmount = 2;
                        if (GUILayout.Button(new GUIContent("4", "Set minimum station crew capacity to 4."), BtnStyle, GUILayout.Width(36f), GUILayout.Height(22f))) SaveInfo.BuildSpaceStationCrewAmount = 4;
                        if (GUILayout.Button(new GUIContent("8", "Set minimum station crew capacity to 8."), BtnStyle, GUILayout.Width(36f), GUILayout.Height(22f))) SaveInfo.BuildSpaceStationCrewAmount = 8;
                        if (GUILayout.Button(new GUIContent("12", "Set minimum station crew capacity to 12."), BtnStyle, GUILayout.Width(38f), GUILayout.Height(22f))) SaveInfo.BuildSpaceStationCrewAmount = 12;
                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(6f);
                    GUILayout.Label("Extra crew seats beyond minimum pay an Over-Capacity Bonus (+$5,000 & +1 Rep per seat).", smallMutedStyle);
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.BuildSpaceStationName,
                ref SaveInfo.BuildSpaceStationDesc);
        }

        private void DrawSpaceStationExpandFields()
        {
            Vessel targetStation = global::MissionControllerEC.MCEParameters.CrewTransferVesselHelper.FindStationVessel(
                0, 0, SaveInfo.BuildStationTargetVesselId, SaveInfo.BuildStationTargetVesselName);

            // Bug fix — Lesson learned: latch conditional UI flags on EventType.Layout so
            // preset/stepper/vessel-cycle clicks during MouseUp never alter the GUILayout tree.
            if (Event.current == null || Event.current.type == EventType.Layout)
            {
                latchedStationHasDelta = SaveInfo.HasAnyStationExpansionDelta();
                latchedStationHasTarget = targetStation != null;
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(92f));
                    if (GUILayout.Button(new GUIContent("Habitation (+4 Seats, +2 Ports)", "Configure an expansion adding 4 crew seats and 2 docking ports."), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.BuildStationExpandCrewSeats = 4;
                        SaveInfo.BuildStationExpandDockingPorts = 2;
                        SaveInfo.BuildStationExpandSolarCount = 0;
                        SaveInfo.BuildStationExpandEcCapacity = 0;
                        SaveInfo.BuildStationExpandFuelCapacity = 0;
                        SaveInfo.BuildStationExpandSpecialty = SaveInfo.StationSpecialtyType.None;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button(new GUIContent("Power (+4 Solar, +4k EC)", "Configure an expansion adding 4 solar generators, 4,000 battery capacity, and 1 docking port."), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.BuildStationExpandCrewSeats = 0;
                        SaveInfo.BuildStationExpandDockingPorts = 1;
                        SaveInfo.BuildStationExpandSolarCount = 4;
                        SaveInfo.BuildStationExpandEcCapacity = 4000;
                        SaveInfo.BuildStationExpandFuelCapacity = 0;
                        SaveInfo.BuildStationExpandSpecialty = SaveInfo.StationSpecialtyType.None;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button(new GUIContent("Fuel Depot (+2k Fuel, +2 Ports)", "Configure an expansion adding 2,000 units of fuel storage and 2 docking ports."), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.BuildStationExpandCrewSeats = 0;
                        SaveInfo.BuildStationExpandDockingPorts = 2;
                        SaveInfo.BuildStationExpandSolarCount = 0;
                        SaveInfo.BuildStationExpandEcCapacity = 0;
                        SaveInfo.BuildStationExpandFuelCapacity = 2000;
                        SaveInfo.BuildStationExpandSpecialty = SaveInfo.StationSpecialtyType.None;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button(new GUIContent("Science (+Lab, +2 Seats)", "Configure an expansion adding a Science Lab module, 2 crew seats, solar power, and a docking port."), BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.BuildStationExpandCrewSeats = 2;
                        SaveInfo.BuildStationExpandDockingPorts = 1;
                        SaveInfo.BuildStationExpandSolarCount = 2;
                        SaveInfo.BuildStationExpandEcCapacity = 2000;
                        SaveInfo.BuildStationExpandFuelCapacity = 0;
                        SaveInfo.BuildStationExpandSpecialty = SaveInfo.StationSpecialtyType.ScienceLab;
                    }
                    GUILayout.FlexibleSpace();
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Target Station / Base", sectionTitleStyle);
                DrawVesselSelectorCard(false);

                if (latchedStationHasTarget)
                {
                    string baselineText = "Current Baseline: resolving...";
                    if (targetStation != null)
                    {
                        var m = global::MissionControllerEC.MCEParameters.StationExpansionParameter.MeasureVesselMetrics(
                            targetStation, (int)SaveInfo.BuildStationExpandSpecialty);
                        baselineText = string.Format("Current Baseline: {0} Seats  \u2022  {1} Power/Solar  \u2022  {2:N0} EC  \u2022  {3} Ports  \u2022  {4:N0} Fuel Cap",
                            m.CrewSeats, m.SolarGenerators, m.EcCapacity, m.DockingPorts, m.FuelCapacity);
                    }
                    GUILayout.Space(3f);
                    GUILayout.Label(baselineText, smallMutedStyle);
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Required Expansion Additions (Net Delta, Multi-Launch Supported)", sectionTitleStyle);

                using (new GUILayout.HorizontalScope())
                {
                    using (new GUILayout.VerticalScope(GUILayout.Width(420f)))
                    {
                        DrawExpandIntStepper("+ Crew Seats:", ref SaveInfo.BuildStationExpandCrewSeats, 0, 16, 1);
                        DrawExpandIntStepper("+ Solar / Power:", ref SaveInfo.BuildStationExpandSolarCount, 0, 12, 1);
                        DrawExpandIntStepper("+ Docking Ports:", ref SaveInfo.BuildStationExpandDockingPorts, 0, 8, 1);
                    }
                    GUILayout.Space(12f);
                    using (new GUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                    {
                        DrawExpandIntStepper("+ Battery (EC):", ref SaveInfo.BuildStationExpandEcCapacity, 0, 16000, 1000);
                        DrawExpandIntStepper("+ Fuel Capacity:", ref SaveInfo.BuildStationExpandFuelCapacity, 0, 16000, 500);
                    }
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("+ Specialty Module:", mutedLabelStyle, GUILayout.Width(135f));
                    DrawSpecialtyButton("None", SaveInfo.StationSpecialtyType.None, 64f);
                    GUILayout.Space(4f);
                    DrawSpecialtyButton("Science Lab", SaveInfo.StationSpecialtyType.ScienceLab, 98f);
                    GUILayout.Space(4f);
                    DrawSpecialtyButton("ISRU Converter", SaveInfo.StationSpecialtyType.IsruConverter, 118f);
                    GUILayout.Space(4f);
                    DrawSpecialtyButton("Cupola", SaveInfo.StationSpecialtyType.CupolaObservation, 74f);
                    GUILayout.FlexibleSpace();
                }

                if (!latchedStationHasDelta)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("Select at least one expansion addition (> 0 or a Specialty Module) to enable contract generation.", warningStyle);
                }
            }
        }

        private void DrawExpandIntStepper(string label, ref int value, int min, int max, int step)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(label, mutedLabelStyle, GUILayout.Width(130f));
                if (GUILayout.Button(new GUIContent("-", string.Format("Decrease {0} requirement by {1:N0}.", label.TrimEnd(':'), step)), BtnStyle, GUILayout.Width(30f), GUILayout.Height(22f)))
                    value = Math.Max(min, value - step);
                GUILayout.Label(value.ToString("N0"), valueLabelStyle, GUILayout.Width(58f));
                if (GUILayout.Button(new GUIContent("+", string.Format("Increase {0} requirement by {1:N0}.", label.TrimEnd(':'), step)), BtnStyle, GUILayout.Width(30f), GUILayout.Height(22f)))
                    value = Math.Min(max, value + step);
                GUILayout.FlexibleSpace();
            }
        }

        private void DrawSpecialtyButton(string label, SaveInfo.StationSpecialtyType type, float width)
        {
            bool active = SaveInfo.BuildStationExpandSpecialty == type;
            string tip = type == SaveInfo.StationSpecialtyType.None
                ? "Do not require a special station module for this expansion."
                : string.Format("Require adding a {0} module to the target station.", label);
            if (GUILayout.Button(new GUIContent(label, tip), active ? (activeToggleBtnStyle ?? BtnStyle) : BtnStyle, GUILayout.Width(width), GUILayout.Height(22f)))
                SaveInfo.BuildStationExpandSpecialty = type;
        }

        internal void DrawCrewTransferFields()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(92f));
                    if (GUILayout.Button("7-Day Visit", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.RoundTrip);
                        SaveInfo.crewAmount = 2;
                        SaveInfo.crewTime = SecondsPerKerbinDay * 7.0;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Staff Station", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.OneWayDelivery);
                        SaveInfo.crewAmount = 3;
                        SaveInfo.crewTime = 0;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("ISS Handover (3)", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.CrewRotation);
                        SaveInfo.crewAmount = 3;
                        SaveInfo.crewTime = SecondsPerKerbinDay;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("VIP Visit (+2)", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.RoundTrip);
                        SaveInfo.crewAmount = 1;
                        SaveInfo.crewTime = SecondsPerKerbinDay * 5.0;
                        SaveInfo.transferTouristTrue = true;
                        SaveInfo.transferTouristAmount = 2;
                    }
                    GUILayout.FlexibleSpace();
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Mission Type & Target Station", sectionTitleStyle);

                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Mission Type:", mutedLabelStyle, GUILayout.Width(92f));
                    if (GUILayout.Button("Round-Trip Visit",
                        SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.RoundTrip ? activeToggleBtnStyle : BtnStyle,
                        GUILayout.Width(132f), GUILayout.Height(24f)))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.RoundTrip);
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("One-Way Delivery",
                        SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery ? activeToggleBtnStyle : BtnStyle,
                        GUILayout.Width(136f), GUILayout.Height(24f)))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.OneWayDelivery);
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Crew Rotation",
                        SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.CrewRotation ? activeToggleBtnStyle : BtnStyle,
                        GUILayout.Width(120f), GUILayout.Height(24f)))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.CrewRotation);
                    }
                    GUILayout.FlexibleSpace();
                }

                string modeSummary;
                if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                    modeSummary = "Launch fresh crew to staff the station or base \u2014 completes on arrival with no return trip.";
                else if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.CrewRotation)
                    modeSummary = "Deliver fresh relief crew and return the current station crew to Kerbin (on your new ship or a docked return craft).";
                else
                    modeSummary = "Launch crew, dock for the stay timer, and return that same crew safely to Kerbin.";
                GUILayout.Label(modeSummary, smallMutedStyle);

                GUILayout.Space(4f);
                DrawVesselSelectorCard(showResourceFill: false);

                if (vessels.Count > 0 && vesselTelemetry.TryGetValue(SaveInfo.crewVesid, out VesselTelemetry selectedTel))
                {
                    if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.CrewRotation)
                    {
                        if (selectedTel.NonTouristCrewCount > 0)
                        {
                            int returnCount = Math.Min(SaveInfo.crewAmount, selectedTel.NonTouristCrewCount);
                            GUILayout.Label(
                                string.Format(
                                    "Handover Plan: {0} relief crew stay aboard; {1} of {2} current crew return to Kerbin.",
                                    SaveInfo.crewAmount, returnCount, selectedTel.NonTouristCrewCount),
                                statusDraftStyle);
                        }
                        else
                        {
                            GUILayout.Label(
                                "This station or base has no crew aboard to rotate. Choose a crewed target or switch to One-Way Delivery.",
                                warningStyle);
                        }
                    }
                    else if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                    {
                        int openSeats = Math.Max(0, selectedTel.CrewCapacity - selectedTel.CrewCount);
                        if (openSeats < SaveInfo.crewAmount)
                        {
                            GUILayout.Label(
                                string.Format(
                                    "Heads up: Target currently has {0} open seat(s) for {1} incoming crew (add living space or leave a ship docked).",
                                    openSeats, SaveInfo.crewAmount),
                                smallMutedStyle);
                        }
                    }
                }

                GUILayout.Space(6f);
                int minCrew = (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.RoundTrip &&
                    SaveInfo.transferTouristTrue && SaveInfo.transferTouristAmount > 0) ? 0 : 1;
                SaveInfo.crewAmount = Math.Max(minCrew, SaveInfo.crewAmount);

                string crewLabel = SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery
                    ? "Crew to Deliver:"
                    : (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.CrewRotation ? "Relief Crew to Send:" : "KSC Crew Required:");
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(crewLabel, mutedLabelStyle, GUILayout.Width(145f));
                    if (GUILayout.Button("-", BtnStyle, GUILayout.Width(34f), GUILayout.Height(22f)))
                        SaveInfo.crewAmount = Math.Max(minCrew, SaveInfo.crewAmount - 1);
                    GUILayout.Label(SaveInfo.crewAmount.ToString(), valueLabelStyle, GUILayout.Width(34f));
                    if (GUILayout.Button("+", BtnStyle, GUILayout.Width(34f), GUILayout.Height(22f)))
                        SaveInfo.crewAmount++;
                    GUILayout.FlexibleSpace();
                }

                if (SaveInfo.crewTransferMode != SaveInfo.CrewTransferMode.OneWayDelivery)
                {
                    GUILayout.Space(4f);
                    string durationLabel = SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.CrewRotation
                        ? "Handover Overlap:"
                        : "Stay Duration:";
                    string durationValue = (SaveInfo.crewTime <= 0 && SaveInfo.crewTransferMode != SaveInfo.CrewTransferMode.RoundTrip)
                        ? "Immediate (no wait)"
                        : Tools.formatTime(SaveInfo.crewTime);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label(durationLabel, mutedLabelStyle, GUILayout.Width(145f));
                        GUILayout.Label(durationValue, valueLabelStyle, GUILayout.Width(160f));
                        if (GUILayout.Button("- Month", BtnStyle, GUILayout.Width(68f), GUILayout.Height(22f))) SaveInfo.crewTime = Math.Max(0, SaveInfo.crewTime - SecondsPerKerbinMonth);
                        if (GUILayout.Button("- Day", BtnStyle, GUILayout.Width(54f), GUILayout.Height(22f))) SaveInfo.crewTime = Math.Max(0, SaveInfo.crewTime - SecondsPerKerbinDay);
                        if (GUILayout.Button("+ Day", BtnStyle, GUILayout.Width(54f), GUILayout.Height(22f))) SaveInfo.crewTime += SecondsPerKerbinDay;
                        if (GUILayout.Button("+ Month", BtnStyle, GUILayout.Width(68f), GUILayout.Height(22f))) SaveInfo.crewTime += SecondsPerKerbinMonth;
                        GUILayout.FlexibleSpace();
                    }
                }

                GUILayout.Space(4f);
                if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                {
                    GUILayout.Label("Tourists are disabled in One-Way Delivery mode (tourists require a return landing on Kerbin).", smallMutedStyle);
                }
                else
                {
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
                            if (GUILayout.Button("-", BtnStyle, GUILayout.Width(34f), GUILayout.Height(22f)))
                            {
                                SaveInfo.transferTouristAmount = Math.Max(0, SaveInfo.transferTouristAmount - 1);
                                if (SaveInfo.transferTouristAmount == 0)
                                    SaveInfo.crewAmount = Math.Max(1, SaveInfo.crewAmount);
                            }
                            GUILayout.Label(SaveInfo.transferTouristAmount.ToString(), valueLabelStyle, GUILayout.Width(34f));
                            if (GUILayout.Button("+", BtnStyle, GUILayout.Width(34f), GUILayout.Height(22f)))
                                SaveInfo.transferTouristAmount = Math.Min(MaxTourists, SaveInfo.transferTouristAmount + 1);
                            GUILayout.FlexibleSpace();
                        }
                    }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.crewTransferName,
                ref SaveInfo.TransferCrewDesc);
        }

        private static void SetCrewTransferMode(SaveInfo.CrewTransferMode newMode)
        {
            if (SaveInfo.crewTransferMode == newMode)
                return;

            SaveInfo.crewTransferMode = newMode;
            if (newMode != SaveInfo.CrewTransferMode.RoundTrip)
            {
                SaveInfo.crewAmount = Math.Max(1, SaveInfo.crewAmount);
                SaveInfo.crewTime = 0;
            }

            bool hasDefaultTitle = string.IsNullOrWhiteSpace(SaveInfo.crewTransferName)
                || string.Equals(SaveInfo.crewTransferName, "Station Crew Rotation", StringComparison.OrdinalIgnoreCase)
                || string.Equals(SaveInfo.crewTransferName, "Station Crew Visit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(SaveInfo.crewTransferName, "Station Crew Delivery", StringComparison.OrdinalIgnoreCase)
                || string.Equals(SaveInfo.crewTransferName, "Station Crew Handover", StringComparison.OrdinalIgnoreCase);
            if (hasDefaultTitle)
            {
                if (newMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                    SaveInfo.crewTransferName = "Station Crew Delivery";
                else if (newMode == SaveInfo.CrewTransferMode.CrewRotation)
                    SaveInfo.crewTransferName = "Station Crew Handover";
                else
                    SaveInfo.crewTransferName = "Station Crew Rotation";
            }

            bool hasDefaultDesc = string.IsNullOrWhiteSpace(SaveInfo.TransferCrewDesc)
                || SaveInfo.TransferCrewDesc.StartsWith("Launch a crew", StringComparison.OrdinalIgnoreCase)
                || SaveInfo.TransferCrewDesc.StartsWith("Deliver fresh", StringComparison.OrdinalIgnoreCase)
                || SaveInfo.TransferCrewDesc.StartsWith("Conduct a full", StringComparison.OrdinalIgnoreCase);
            if (hasDefaultDesc)
            {
                if (newMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                    SaveInfo.TransferCrewDesc = "Deliver fresh crew to the selected station or base and leave them aboard for ongoing operations.";
                else if (newMode == SaveInfo.CrewTransferMode.CrewRotation)
                    SaveInfo.TransferCrewDesc = "Conduct a full station crew handover: deliver relief crew aboard and return the outgoing crew safely to Kerbin.";
                else
                    SaveInfo.TransferCrewDesc = "Launch a crew transfer mission to dock with the selected station or base.";
            }
        }

        internal void DrawResourceSupplyFields()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(92f));
                    if (GUILayout.Button("Top-Up (500)", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f))) SetSupplyAmount(500);
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Tanker (2,000)", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f))) SetSupplyAmount(2000);
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Heavy Depot (5,000)", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f))) SetSupplyAmount(5000);
                    GUILayout.FlexibleSpace();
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
                    GUILayout.Label("Resource:", mutedLabelStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("< Prev", BtnStyle, GUILayout.Width(64f), GUILayout.Height(22f)) && resCount > 0)
                    {
                        selectedResourceIndex = Tools.CycleIndex(selectedResourceIndex, -1, resCount);
                        SaveInfo.ResourceName = settings.SupplyResourceList[selectedResourceIndex];
                    }
                    GUILayout.Space(8f);
                    GUILayout.Label(SaveInfo.ResourceName, valueLabelStyle, GUILayout.Width(160f));
                    if (GUILayout.Button("Next >", BtnStyle, GUILayout.Width(64f), GUILayout.Height(22f)) && resCount > 0)
                    {
                        selectedResourceIndex = Tools.CycleIndex(selectedResourceIndex, 1, resCount);
                        SaveInfo.ResourceName = settings.SupplyResourceList[selectedResourceIndex];
                    }
                    GUILayout.FlexibleSpace();
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Amount:", mutedLabelStyle, GUILayout.Width(95f));
                    string edited = GUILayout.TextField(supplyAmountInput, FieldStyle, GUILayout.Width(100f));
                    if (edited != supplyAmountInput)
                    {
                        supplyAmountInput = edited;
                        double parsed;
                        if (double.TryParse(edited, out parsed) && !double.IsNaN(parsed) && !double.IsInfinity(parsed))
                            SaveInfo.supplyAmount = Math.Max(1.0, parsed);
                    }
                    GUILayout.Space(6f);
                    if (GUILayout.Button("-1000", BtnStyle, GUILayout.Width(54f), GUILayout.Height(22f))) AdjustSupplyAmount(-1000);
                    if (GUILayout.Button("-100", BtnStyle, GUILayout.Width(48f), GUILayout.Height(22f))) AdjustSupplyAmount(-100);
                    if (GUILayout.Button("+100", BtnStyle, GUILayout.Width(48f), GUILayout.Height(22f))) AdjustSupplyAmount(100);
                    if (GUILayout.Button("+1000", BtnStyle, GUILayout.Width(54f), GUILayout.Height(22f))) AdjustSupplyAmount(1000);
                    GUILayout.FlexibleSpace();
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
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(92f));
                    if (GUILayout.Button("Crewed Sample Return", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.SampleReturnAutomated = false;
                        SaveInfo.SampleReturnCrew = Math.Max(1, SaveInfo.SampleReturnCrew);
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Automated Probe Return", BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                    {
                        SaveInfo.SampleReturnAutomated = true;
                        SaveInfo.SampleReturnCrew = 0;
                    }
                    GUILayout.FlexibleSpace();
                }
            }

            using (new GUILayout.HorizontalScope())
            {
                using (new GUILayout.VerticalScope(boxStyle, GUILayout.Width(425f)))
                {
                    GUILayout.Label("Sample Target Body", sectionTitleStyle);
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
                }

                GUILayout.Space(6f);

                using (new GUILayout.VerticalScope(boxStyle, GUILayout.ExpandWidth(true)))
                {
                    GUILayout.Label("Return Profile & Crew", sectionTitleStyle);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Expedition Type:", mutedLabelStyle, GUILayout.Width(118f));
                        if (GUILayout.Button("Crewed Lander", !SaveInfo.SampleReturnAutomated ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(122f), GUILayout.Height(24f)))
                        {
                            SaveInfo.SampleReturnAutomated = false;
                            SaveInfo.SampleReturnCrew = Math.Max(1, SaveInfo.SampleReturnCrew);
                        }
                        GUILayout.Space(4f);
                        if (GUILayout.Button("Automated Probe", SaveInfo.SampleReturnAutomated ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(134f), GUILayout.Height(24f)))
                        {
                            SaveInfo.SampleReturnAutomated = true;
                            SaveInfo.SampleReturnCrew = 0;
                        }
                        GUILayout.FlexibleSpace();
                    }

                    if (!SaveInfo.SampleReturnAutomated)
                    {
                        GUILayout.Space(4f);
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Label("Required Crew:", mutedLabelStyle, GUILayout.Width(118f));
                            if (GUILayout.Button("-", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                                SaveInfo.SampleReturnCrew = Math.Max(1, SaveInfo.SampleReturnCrew - 1);
                            GUILayout.Label(SaveInfo.SampleReturnCrew.ToString(), valueLabelStyle, GUILayout.Width(32f));
                            if (GUILayout.Button("+", BtnStyle, GUILayout.Width(32f), GUILayout.Height(22f)))
                                SaveInfo.SampleReturnCrew++;
                            GUILayout.FlexibleSpace();
                        }
                    }
                    else
                    {
                        GUILayout.Space(4f);
                        GUILayout.Label("Automated Probe Return requires 0 crew and pays ~75% of crewed expedition rewards.", smallMutedStyle);
                    }
                }
            }

            DrawTitleDescSection(
                ref SaveInfo.SampleReturnName,
                ref SaveInfo.SampleReturnDesc);
        }

        private void DrawModularDurationBtn(string label, double seconds, ref double targetField)
        {
            bool active = Math.Abs(targetField - seconds) < 1.0;
            if (GUILayout.Button(label, active ? activeToggleBtnStyle : BtnStyle, GUILayout.Width(54f), GUILayout.Height(22f)))
                targetField = seconds;
        }

        // Bug Fix & Lesson: Found during EVA Attach Part playtesting that manually matching the target vessel's
        // body/mode/orbit was tedious. Auto-syncs destination, Orbit mode, altitude, and inclination to the
        // selected orbiting vessel (may still need refinement for highly eccentric or retrograde targets).
        private void SyncModularOrbitToTarget(OrbitingVesselTarget target)
        {
            if (target == null)
                return;

            SaveInfo.ModularMode = SaveInfo.ModularMissionMode.Orbit;
            if (target.Body != null && FlightGlobals.Bodies != null)
            {
                int bodyIdx = FlightGlobals.Bodies.IndexOf(target.Body);
                if (bodyIdx >= 0)
                    SaveInfo.ModularMissionBodyIDX = bodyIdx;
            }
            SaveInfo.ModularAltMeters = target.OrbitAltMeters;
            modularAltInput = Math.Round(target.OrbitAltMeters).ToString("F0");
            SaveInfo.ModularIncDeg = target.InclinationDeg;
        }

        // Filters orbitingTargets to circular Probe/Relay satellites (eccentricity <= 0.03) around the selected body.
        private List<OrbitingVesselTarget> GetCircularPhaseAnchors(CelestialBody body)
        {
            List<OrbitingVesselTarget> result = new List<OrbitingVesselTarget>();
            if (body == null)
                return result;

            for (int i = 0; i < orbitingTargets.Count; i++)
            {
                OrbitingVesselTarget t = orbitingTargets[i];
                if (t != null &&
                    t.Body == body &&
                    (t.Type == VesselType.Probe || t.Type == VesselType.Relay) &&
                    t.Eccentricity <= 0.03)
                {
                    result.Add(t);
                }
            }
            return result;
        }

        private void SyncComSatToPhaseAnchor(OrbitingVesselTarget anchor)
        {
            if (anchor == null)
                return;
            SaveInfo.comSatAnchorPersistentId = anchor.PersistentId;
            SaveInfo.comSatAnchorName = anchor.Name;
            SaveInfo.comSatmaxOrbital = anchor.OrbitAltMeters;
            SaveInfo.comSatminOrbital = anchor.ExactInclinationDeg;
            SyncNumericTextFields();
        }

        private void SyncModularToPhaseAnchor(OrbitingVesselTarget anchor)
        {
            if (anchor == null)
                return;
            SaveInfo.ModularPhaseAnchorPersistentId = anchor.PersistentId;
            SaveInfo.ModularPhaseAnchorName = anchor.Name;
            SaveInfo.ModularAltMeters = anchor.OrbitAltMeters;
            modularAltInput = Math.Round(anchor.OrbitAltMeters).ToString("F0");
            SaveInfo.ModularIncDeg = Math.Max(0.0, Math.Min(180.0, Math.Abs(anchor.ExactInclinationDeg)));
        }

        private void DrawPhaseSpacingPresets(ref double phaseDeg)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Spacing:", smallMutedStyle, GUILayout.Width(55f));
                DrawPhasePresetBtn("180\u00b0 (2-Sat)", 180.0, ref phaseDeg);
                DrawPhasePresetBtn("120\u00b0 Ahead", 120.0, ref phaseDeg);
                DrawPhasePresetBtn("120\u00b0 Behind", -120.0, ref phaseDeg);
                DrawPhasePresetBtn("90\u00b0 Ahead", 90.0, ref phaseDeg);
                DrawPhasePresetBtn("90\u00b0 Behind", -90.0, ref phaseDeg);
            }
        }

        private void DrawPhasePresetBtn(string label, double targetDeg, ref double phaseDeg)
        {
            bool active = Math.Abs(phaseDeg - targetDeg) < 0.5;
            if (GUILayout.Button(label, active ? activeToggleBtnStyle : BtnStyle, GUILayout.ExpandWidth(false), GUILayout.Height(22f)))
                phaseDeg = targetDeg;
        }

        // Returns EVA-attachable small parts currently unlocked in R&D (falls back to OX-STAT if none are found).
        private static List<KeyValuePair<string, string>> GetUnlockedEvaParts()
        {
            string[,] candidates =
            {
                { "solarPanels5", "OX-STAT Solar Panel" },
                { "longAntenna", "Communotron 16" },
                { "radPanelSm", "Radiator Panel (small)" },
                { "batteryPack", "Z-100 Battery" },
                { "sensorThermometer", "2HOT Thermometer" }
            };

            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < candidates.GetLength(0); i++)
            {
                string partId = candidates[i, 0];
                string label = candidates[i, 1];
                AvailablePart ap = PartLoader.getPartInfoByName(partId);
                if (ap != null && (ResearchAndDevelopment.Instance == null || ResearchAndDevelopment.PartTechAvailable(ap)))
                    list.Add(new KeyValuePair<string, string>(partId, ap.title ?? label));
            }
            if (list.Count == 0)
                list.Add(new KeyValuePair<string, string>("solarPanels5", "OX-STAT Solar Panel"));
            return list;
        }

        private void DrawModularMissionGuide()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("1. Mission Modes (Pick Your Flight Profile)", sectionTitleStyle);
                GUILayout.Label(
                    "\u2022 Flyby: Pass between the safe minimum altitude and your Max Flyby altitude.\n" +
                    "\u2022 Orbit: Reach stable orbit around the target body (required for Orbit Hold & Tight Orbit).\n" +
                    "\u2022 Landing: Touch down safely on any solid surface body.\n" +
                    "\u2022 Landing + Return: Land on the target body and return safely to Kerbin (required for Sample Return).",
                    mutedLabelStyle);
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("2. Objectives (Pick 1 to 4 Mix-and-Match Goals)", sectionTitleStyle);
                GUILayout.Label(
                    "\u2022 Orbit Hold Timer: Stay in orbit of the target body for 6h\u20133d (Orbit mode).\n" +
                    "\u2022 Satellite Spec & Freq Lock: Attach a Probe Core with MC Satellite Panel, match Type & Frequency, and transmit.\n" +
                    "\u2022 Stock Sci: Complete any stock KSP science experiment (Space in Flyby/Orbit, Surface in Landing).\n" +
                    "\u2022 Ionization / Mass Spec / Sample Return: MCE orbital scan, lander scan, or recovered surface sample.\n" +
                    "\u2022 Crew / Tourists / Uncrewed: Require 0 crew (Probe), 1\u20136 Kerbals, or 1\u20136 VIP Tourists (with Kerbin return).\n" +
                    "\u2022 Plant a Flag (Stock): Plant a flag on a non-home solid body (crewed Landing modes).\n" +
                    "\u2022 Return Home (Land & Recover on Kerbin): Add a safe Kerbin return/recovery to Flyby, Orbit, or Landing missions.\n" +
                    "\u2022 EVA Attach Part (Stock): Pick an orbiting satellite/station and EVA-attach a part with an Engineer.\n" +
                    "\u2022 Dock with Station / Base or 2-Launch Rendezvous: Dock with an existing Station/Base, OR launch 2 separate vessels after accepting and dock them in orbit (Gemini-style; single-launch redocking won't count).\n" +
                    "\u2022 Optional Repair Panel Bonus: Bring an MCE Repair Panel for extra Funds (when unlocked).",
                    mutedLabelStyle);
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("3. Challenge Modifiers & Presets", sectionTitleStyle);
                GUILayout.Label(
                    "\u2022 Tight Orbit Tolerance (+25% Funds/Rep): Enforces tight Apoapsis/Periapsis & Inclination windows (Orbit mode).\n" +
                    "\u2022 Rush Deadline (+20% Funds/Rep): Cuts contract deadline in half for faster payouts.\n" +
                    "\u2022 Over-Capacity Bonus: Bringing extra crew seats beyond mission requirements pays bonus Funds & Rep.\n" +
                    "\u2022 Saved User Presets: Save your favorite setups to PluginData/ModularMissionPresets.cfg and reload them anytime.",
                    mutedLabelStyle);
            }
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
                    filterSearchText = GUILayout.TextField(filterSearchText ?? string.Empty, FieldStyle);
                    if (GUILayout.Button("Clear", BtnStyle, GUILayout.Width(64f), GUILayout.Height(22f)))
                        filterSearchText = string.Empty;
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    DrawScopeButton("All", FilterGroupScope.All);
                    GUILayout.Space(4f);
                    DrawScopeButton("Stock", FilterGroupScope.Stock);
                    GUILayout.Space(4f);
                    DrawScopeButton("Mission Controller", FilterGroupScope.MissionController);
                    GUILayout.Space(4f);
                    DrawScopeButton("Mods", FilterGroupScope.Mod);
                    GUILayout.FlexibleSpace();
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Enable Shown", BtnStyle, GUILayout.Width(120f), GUILayout.Height(24f)))
                    {
                        ContractFilterManager.SetMultipleEnabled(visibleEntries, true);
                        filterStatusMessage = string.Format("Enabled {0} contract type(s).", visibleEntries.Count);
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Disable Shown", BtnStyle, GUILayout.Width(120f), GUILayout.Height(24f)))
                    {
                        ContractFilterManager.SetMultipleEnabled(visibleEntries, false);
                        filterStatusMessage = string.Format("Disabled {0} contract type(s).", visibleEntries.Count);
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Clear Disabled Offers", BtnStyle, GUILayout.Width(165f), GUILayout.Height(24f)))
                    {
                        int cleared = ContractFilterManager.ClearDisabledOfferedContracts();
                        filterStatusMessage = cleared > 0
                            ? string.Format("Withdrew {0} disabled offer(s) from Mission Control.", cleared)
                            : "No disabled offers currently in Mission Control.";
                    }
                    GUILayout.FlexibleSpace();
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
            GUIStyle style = filterScope == scope ? activeToggleBtnStyle : BtnStyle;
            if (GUILayout.Button(label, style, GUILayout.MinWidth(82f), GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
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
                    if (GUILayout.Button("All On", BtnStyle, GUILayout.Width(64f), GUILayout.Height(22f)))
                    {
                        ContractFilterManager.SetMultipleEnabled(entries, true);
                        filterStatusMessage = string.Format("Enabled all contracts in {0}.", sourceName);
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("All Off", BtnStyle, GUILayout.Width(64f), GUILayout.Height(22f)))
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
                        bool nowEnabled = GUILayout.Toggle(wasEnabled, " " + entry.DisplayName, GUILayout.Width(260f));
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
            Contract existing = def.FindExistingContract();
            bool isPending = def.IsPending != null && def.IsPending();
            bool techReady = def.MeetsTechRequirement();

            DossierStatusIcon statusIcon = existing != null
                ? DossierStatusIcon.Active
                : ((isPending || !techReady) ? DossierStatusIcon.Warning : DossierStatusIcon.Ready);

            string pillText = existing != null
                ? (existing.ContractState == Contract.State.Active ? "Active" : "Offered")
                : (isPending ? "Queued" : (techReady ? "Ready" : "Tech Locked"));

            GUIStyle pillStyle = existing != null
                ? statusPillActiveStyle
                : ((isPending || !techReady) ? statusPillWarnStyle : statusPillReadyStyle);

            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D icon = dossierIcons != null ? dossierIcons.GetTemplateTabIcon(def.Id) : null;
                    Rect slot = GUILayoutUtility.GetRect(24f, 24f, GUILayout.Width(24f), GUILayout.Height(24f));
                    if (icon != null)
                        GUI.DrawTexture(slot, icon, ScaleMode.ScaleToFit);

                    GUILayout.Space(8f);

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label(def.DisplayTitle, cardGreenTitleStyle);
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
                            GUILayout.Label("Draft \u2014 Customize details below then solicit Sponsor Agency bids", statusDraftStyle);
                        }
                    }

                    GUILayout.FlexibleSpace();

                    Texture2D statusTex = dossierIcons != null ? dossierIcons.GetStatusIcon(statusIcon) : null;
                    if (statusIcon == DossierStatusIcon.Active || statusIcon == DossierStatusIcon.Ready)
                        MceUiThemeKit.DrawPulsingIcon(statusTex, 18f, 3.2f, 0.62f);
                    else
                        DrawInlineIcon(statusTex, 18f);
                    GUILayout.Space(4f);
                    GUILayout.Label(pillText, pillStyle, GUILayout.ExpandWidth(false), GUILayout.Height(22f));
                    GUILayout.Space(8f);

                    if (GUILayout.Button("Reset Defaults", BtnStyle, GUILayout.Width(112f), GUILayout.Height(24f)))
                    {
                        def.ResetDefaults?.Invoke();
                        RefreshVessels();
                        SyncResourceIndex();
                        SyncNumericTextFields();
                    }
                }

                if (!techReady && !string.IsNullOrEmpty(def.TechWarning))
                {
                    GUILayout.Space(2f);
                    using (new GUILayout.HorizontalScope())
                    {
                        DrawInlineIcon(dossierIcons != null ? dossierIcons.GetStatusIcon(DossierStatusIcon.Warning) : null, 16f);
                        GUILayout.Space(4f);
                        GUILayout.Label("Note: " + def.TechWarning, warningStyle);
                    }
                }
            }
        }

        private static void DrawInlineIcon(Texture2D tex, float size)
        {
            if (tex == null)
                return;
            Rect r = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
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
                Rect previewSlot = GUILayoutUtility.GetRect(112f, 88f, GUILayout.Width(112f), GUILayout.Height(88f));
                ContractBuilderVisuals.DrawAnimatedBodyPreview(previewSlot, currentBody, showOrbitPreview, apoMeters, incDeg);

                GUILayout.Space(10f);

                using (new GUILayout.VerticalScope())
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("< Prev", BtnStyle, GUILayout.Width(58f), GUILayout.Height(22f)) && bodyCount > 1)
                            onIndexChanged?.Invoke(Tools.CycleIndex(currentIdx, -1, bodyCount, 1));

                        GUILayout.Space(6f);
                        GUILayout.Label(currentBody != null ? currentBody.bodyName : "Unknown", mastheadTitleStyle);
                        GUILayout.FlexibleSpace();

                        if (GUILayout.Button("Next >", BtnStyle, GUILayout.Width(58f), GUILayout.Height(22f)) && bodyCount > 1)
                            onIndexChanged?.Invoke(Tools.CycleIndex(currentIdx, 1, bodyCount, 1));
                    }

                    GUILayout.Space(3f);
                    if (GUILayout.Button("Browse Bodies...", BtnStyle, GUILayout.Width(120f), GUILayout.Height(22f)))
                        onOpenBodyPicker?.Invoke();

                    GUILayout.Space(4f);
                    if (currentBody != null)
                    {
                        double g = currentBody.GeeASL;
                        string atmo = currentBody.atmosphere
                            ? string.Format("Atmo {0:N0} km", currentBody.atmosphereDepth / 1000.0)
                            : "Vacuum";
                        string surf = currentBody.hasSolidSurface ? "Solid Surface" : "Gas Giant";
                        GUILayout.Label(
                            string.Format("Gravity: {0:0.00}g  \u2022  {1}  \u2022  {2}", g, atmo, surf),
                            smallMutedStyle);
                        GUILayout.Label(
                            string.Format("Reward: {0:0.##}x  \u2022  Radius: {1:N0} km", bodyWeight, currentBody.Radius / 1000.0),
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
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Refresh", BtnStyle, GUILayout.Width(76f), GUILayout.Height(22f)))
                        RefreshVessels();
                }
                return;
            }

            SupplyVesselList current = vessels[selectedVesselIndex];
            VesselTelemetry tel;
            vesselTelemetry.TryGetValue(current.vesselId, out tel);

            using (new GUILayout.VerticalScope(subtleCardStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("< Prev", BtnStyle, GUILayout.Width(58f), GUILayout.Height(22f)))
                    {
                        selectedVesselIndex = Tools.CycleIndex(selectedVesselIndex, -1, vessels.Count);
                        ApplySelectedVesselToSaveInfo();
                    }
                    GUILayout.Space(8f);
                    GUILayout.Label(current.vesselName, cardTitleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Next >", BtnStyle, GUILayout.Width(58f), GUILayout.Height(22f)))
                    {
                        selectedVesselIndex = Tools.CycleIndex(selectedVesselIndex, 1, vessels.Count);
                        ApplySelectedVesselToSaveInfo();
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Refresh", BtnStyle, GUILayout.Width(68f), GUILayout.Height(22f)))
                        RefreshVessels();
                }

                if (tel != null)
                {
                    GUILayout.Space(2f);
                    GUILayout.Label(
                        string.Format("{0}  \u2022  Crew Aboard: {1}/{2}", tel.SituationText, tel.CrewCount, tel.CrewCapacity),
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
                    GUILayout.Label("Title:", mutedLabelStyle, GUILayout.Width(74f));
                    title = GUILayout.TextField(title ?? string.Empty, 100, FieldStyle);
                }
                GUILayout.Space(3f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Briefing:", mutedLabelStyle, GUILayout.Width(74f));
                    description = GUILayout.TextArea(description ?? string.Empty, 500, AreaStyle, GUILayout.Height(46f));
                }
            }
        }

        // Pinned bottom Mission Summary, Payout Strip, validation status, and Agency Bid actions.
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
            double estScience = Math.Round(preview.BaseScience * payoutMult * bodyWeight);

            Contract existing = def.FindExistingContract();
            bool careerAvailable = ContractSystem.Instance != null;
            bool techReady = def.MeetsTechRequirement();
            bool canSolicit = existing == null && careerAvailable && techReady && preview.IsValid;

            DossierStatusIcon stripIcon = existing != null
                ? DossierStatusIcon.Active
                : (canSolicit ? DossierStatusIcon.Ready : DossierStatusIcon.Warning);
            string stripPillText = existing != null
                ? (existing.ContractState == Contract.State.Active ? "Active" : "Offered")
                : (canSolicit ? "Ready to Solicit" : (!careerAvailable ? "Career Only" : (!techReady ? "Tech Locked" : "Needs Setup")));
            GUIStyle stripPillStyle = existing != null
                ? statusPillActiveStyle
                : (canSolicit ? statusPillReadyStyle : statusPillWarnStyle);

            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D stripTex = dossierIcons != null ? dossierIcons.GetStatusIcon(stripIcon) : null;
                    if (stripIcon == DossierStatusIcon.Active || stripIcon == DossierStatusIcon.Ready)
                        MceUiThemeKit.DrawPulsingIcon(stripTex, 18f, 3.2f, 0.62f);
                    else
                        DrawInlineIcon(stripTex, 18f);
                    GUILayout.Space(6f);

                    if (string.Equals(def.Id, "ModularMission", StringComparison.Ordinal))
                    {
                        int objCount = SaveInfo.GetModularObjectiveCount();
                        GUIStyle countStyle = (objCount >= 1 && objCount <= 4) ? statusActiveStyle : warningStyle;
                        GUILayout.Label(string.Format("Objectives: {0}/4", objCount), countStyle, GUILayout.ExpandWidth(false));
                        GUILayout.Label("  \u2022  ", smallMutedStyle, GUILayout.ExpandWidth(false));
                        string bodyLabel = body != null ? Tools.GetCleanBodyName(body) : "Target";
                        GUILayout.Label(string.Format("{0} ({1})", bodyLabel, SaveInfo.ModularMode), valueLabelStyle);
                    }
                    else
                    {
                        GUILayout.Label("Mission Summary & Payout", sectionTitleStyle);
                    }

                    GUILayout.FlexibleSpace();
                    GUILayout.Label(stripPillText, stripPillStyle, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
                    GUILayout.Space(6f);
                    if (GUILayout.Button(showPinnedSummaryDetails ? "Hide \u25b4" : "Details \u25be", BtnStyle, GUILayout.Width(82f), GUILayout.Height(20f)))
                        showPinnedSummaryDetails = !showPinnedSummaryDetails;
                }

                if (showPinnedSummaryDetails && !string.IsNullOrEmpty(preview.Summary))
                {
                    GUILayout.Space(3f);
                    GUILayout.Label(preview.Summary, smallMutedStyle);
                }

                if (existing == null && !careerAvailable)
                {
                    GUILayout.Space(2f);
                    GUILayout.Label("Contracts are only available in Career mode.", warningStyle);
                }
                else if (existing == null && !preview.IsValid && !string.IsNullOrEmpty(preview.InvalidReason))
                {
                    GUILayout.Space(2f);
                    GUILayout.Label(preview.InvalidReason, warningStyle);
                }

                GUILayout.Space(3f);
                string sciSegment = estScience > 0 ? string.Format("  |  Sci +{0:N0}", estScience) : string.Empty;
                string payoutText = string.Format(
                    "Payout ({0:0.##}x mult, {1:0.##}x body):  Adv +${2:N0}  |  Comp +${3:N0}  |  Fail -${4:N0}{5}  |  Rep {6}",
                    payoutMult, bodyWeight, estAdvance, estCompletion, estFailure, sciSegment, preview.RepRange ?? "-");

                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(payoutText, smallMutedStyle);
                    GUILayout.FlexibleSpace();

                    if (existing != null)
                    {
                        if (existing.ContractState == Contract.State.Offered)
                        {
                            if (GUILayout.Button("Withdraw Offer", BtnStyle, GUILayout.Width(140f), GUILayout.Height(28f)))
                            {
                                existing.Withdraw();
                                def.SetPending?.Invoke(false);
                                GameEvents.Contract.onContractsListChanged.Fire();
                                bidStatusMessage = "Withdrew Mission Control offer \u2014 ready for new agency bids.";
                            }
                        }
                        else if (def.IsPending != null && def.IsPending())
                        {
                            if (GUILayout.Button("Clear Queued Flag", BtnStyle, GUILayout.Width(145f), GUILayout.Height(28f)))
                                def.SetPending?.Invoke(false);
                        }
                    }
                    else
                    {
                        if (def.IsPending != null && def.IsPending())
                        {
                            if (GUILayout.Button("Clear Queue", BtnStyle, GUILayout.Width(115f), GUILayout.Height(28f)))
                            {
                                def.SetPending?.Invoke(false);
                                bidStatusMessage = "Cleared legacy queue flag.";
                            }
                            GUILayout.Space(6f);
                        }

                        GUI.enabled = canSolicit;
                        string solicitTip = canSolicit
                            ? "Request competing contract bids from Kerbal Space Program agencies for this custom mission."
                            : (!careerAvailable
                                ? "Custom contracts can only be solicited in Career mode."
                                : (!techReady
                                    ? "Required technologies for this mission are not unlocked yet."
                                    : "Complete all required mission parameters before requesting agency bids."));
                        if (GUILayout.Button(new GUIContent("Request Agency Bids...", solicitTip), primaryActionBtnStyle, GUILayout.Width(186f), GUILayout.Height(28f)))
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
                    }
                }
            }
        }

        #endregion
    }
}
