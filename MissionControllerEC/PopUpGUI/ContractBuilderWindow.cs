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
        private static Rect ledgerRect = new Rect(
            Math.Max(20f, (Screen.width - 980f) * 0.5f),
            Math.Max(20f, (Screen.height - 640f) * 0.5f),
            980f,
            640f);
        private static int activeTabIndex;
        private static int lastContractTabIndex;
        private static bool showLedgerWindow;
        private static bool showUiStyleWindow;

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
        private string modularPresetName = "My Preset";
        private List<ModularMissionPresetStore.PresetEntry> modularPresets;
        private int modularPresetIdx;
        private int modularDockVesselIdx;
        private int modularEvaVesselIdx;
        private int modularEvaPartIdx;
        private int modularPhaseAnchorIdx;
        private int comSatPhaseAnchorIdx;
        private bool showModularGuide;
        private string modularPresetStatus = string.Empty;
        private string filterSearchText = string.Empty;
        private string filterStatusMessage = string.Empty;
        private string bidStatusMessage = string.Empty;
        private FilterGroupScope filterScope = FilterGroupScope.All;
        private Vector2 sidebarScrollPos;
        private Vector2 bodyScrollPos;
        private Vector2 addonBtnScrollPos;

        private bool stylesInitialized;
        private MceUiTheme lastStyleTheme;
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
        private GUIStyle disabledMastheadBtnStyle;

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
            modularAltInput = Math.Round(SaveInfo.ModularAltMeters).ToString("F0");
        }

        private void InitStyles()
        {
            // Rebuild GUIStyles whenever the user switches UI themes so changes apply live without reopening the window.
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme)
                return;

            stylesInitialized = true;
            lastStyleTheme = theme;
            // null = default Unity IMGUI skin (2014 retro look); HighLogic.Skin = KSP's native skin (used as base for AI & Vanilla KSP).
            GUI.skin = theme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            windowBgTex = MakeTex(windowBgTex, new Color(0.10f, 0.12f, 0.16f, 0.97f));
            boxBgTex = MakeTex(boxBgTex, new Color(0.06f, 0.08f, 0.11f, 0.92f));
            selectedBoxTex = MakeTex(selectedBoxTex, new Color(0.14f, 0.22f, 0.31f, 0.96f));
            headerBgTex = MakeTex(headerBgTex, new Color(0.08f, 0.13f, 0.19f, 0.96f));

            windowStyle = new GUIStyle(GUI.skin.window);
            if (theme == MceUiTheme.AiCodedUi)
            {
                windowStyle.normal.background = windowBgTex;
                windowStyle.onNormal.background = windowBgTex;
                windowStyle.focused.background = windowBgTex;
                windowStyle.onFocused.background = windowBgTex;
                windowStyle.active.background = windowBgTex;
                windowStyle.onActive.background = windowBgTex;
            }

            boxStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
                boxStyle.normal.background = boxBgTex;
            boxStyle.padding = new RectOffset(10, 10, 8, 8);

            selectedBoxStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
                selectedBoxStyle.normal.background = selectedBoxTex;
            else if (theme == MceUiTheme.VanillaKspUi)
                selectedBoxStyle.normal.background = HighLogic.Skin.button.onNormal.background;
            selectedBoxStyle.padding = new RectOffset(10, 10, 8, 8);

            headerBoxStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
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

            Color mutedBtnText = new Color(0.60f, 0.65f, 0.72f, 0.85f);
            disabledMastheadBtnStyle = new GUIStyle(GUI.skin.button)
            {
                normal = { textColor = mutedBtnText },
                hover = { textColor = new Color(0.75f, 0.80f, 0.86f, 0.95f) },
                active = { textColor = mutedBtnText }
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
            GUI.skin = ContractBuilderVisuals.CurrentUiTheme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            if (showLedgerWindow)
            {
                ledgerRect = ClickThruBlocker.GUILayoutWindow(
                    WindowId + 1,
                    ledgerRect,
                    DrawLedgerWindow,
                    "Mission Controller — Career Recovery Ledger",
                    windowStyle,
                    GUILayout.Width(980f));
                return;
            }

            if (showUiStyleWindow)
            {
                windowRect = ClickThruBlocker.GUILayoutWindow(
                    WindowId,
                    windowRect,
                    DrawUiStyleWindow,
                    "Mission Controller — UI Style",
                    windowStyle,
                    GUILayout.Width(WindowWidth));
                return;
            }

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                "Mission Controller — Custom Mission Dossier",
                windowStyle,
                GUILayout.Width(WindowWidth));
        }

        private void DrawLedgerWindow(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(headerBoxStyle))
                {
                    GUILayout.Label("Stage Recovery — Career Recovery Ledger", mastheadTitleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Contracts", GUILayout.Width(160f), GUILayout.Height(28f)))
                        showLedgerWindow = false;
                    GUILayout.Space(6f);
                    if (GUILayout.Button("Close", GUILayout.Width(80f), GUILayout.Height(28f)))
                    {
                        showLedgerWindow = false;
                        Close();
                    }
                }

                GUILayout.Space(6f);
                historyUI.Draw(540f, 940f);
            }

            GUI.DragWindow();
        }

        private void DrawUiStyleWindow(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(headerBoxStyle))
                {
                    GUILayout.Label("Mission Controller — Choose UI Style", mastheadTitleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Contracts", GUILayout.Width(160f), GUILayout.Height(28f)))
                        showUiStyleWindow = false;
                    GUILayout.Space(6f);
                    if (GUILayout.Button("Close", GUILayout.Width(80f), GUILayout.Height(28f)))
                    {
                        showUiStyleWindow = false;
                        Close();
                    }
                }

                GUILayout.Space(8f);
                ContractBuilderVisuals.DrawUiThemeSelector(boxStyle, sectionTitleStyle, mutedLabelStyle, activeToggleBtnStyle);
            }

            GUI.DragWindow();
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
                            historyUI.Draw(490f, 582f);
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
                        ContractBuilderVisuals.GetHeaderButtonIcon("ContractFilters"),
                        activeTabIndex == filterTabIndex,
                        () =>
                        {
                            int target = activeTabIndex == filterTabIndex ? lastContractTabIndex : filterTabIndex;
                            SelectTab(target, defs, filterTabIndex);
                        });

                    GUILayout.Space(6f);

                    DrawMastheadButton(
                        "Ledger",
                        ContractBuilderVisuals.GetHeaderButtonIcon("Ledger"),
                        showLedgerWindow,
                        () =>
                        {
                            BodySelection.CloseIfOpen();
                            ContractBidWindow.Close();
                            showLedgerWindow = true;
                        });

                    GUILayout.Space(6f);

                    DrawMastheadButton(
                        "What's New",
                        null,
                        false,
                        () =>
                        {
                            BodySelection.CloseIfOpen();
                            ContractBidWindow.Close();
                            PopUpGUI.WhatsNewWindow.Open();
                        });

                    IReadOnlyList<MC3MenuButton> extButtons = MC3Api.GetRegisteredMenuButtons();
                    if (extButtons.Count == 1)
                    {
                        GUILayout.Space(6f);
                        DrawExternalMastheadButton(extButtons[0]);
                    }
                    else if (extButtons.Count == 0)
                    {
                        GUILayout.Space(6f);
                        DrawExternalPlaceholderButton();
                    }
                }

                IReadOnlyList<MC3MenuButton> extraRowButtons = MC3Api.GetRegisteredMenuButtons();
                if (extraRowButtons.Count > 1)
                {
                    GUILayout.Space(4f);
                    DrawWrappedExternalMastheadRow(extraRowButtons, WindowWidth - 40f);
                }
            }
        }

        private void DrawWrappedExternalMastheadRow(IReadOnlyList<MC3MenuButton> buttons, float availableWidth)
        {
            const float prefixLabelW = 64f;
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
                float estWidth = Math.Max(96f, 18f + iconExtra + label.Length * 7.2f);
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
                addonBtnScrollPos = GUILayout.BeginScrollView(addonBtnScrollPos, GUILayout.Height(114f));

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
                    GUILayout.Space(4f);
            }

            if (useScroll)
                GUILayout.EndScrollView();
        }

        private void DrawExternalPlaceholderButton()
        {
            Texture2D icon = ContractBuilderVisuals.GetHeaderButtonIcon("Extensions");
            const string tooltip = "Expansion slot — install an MC3 add-on mod (such as Mining & Logistics) to enable.";
            GUIContent content = icon != null
                ? new GUIContent(" Add-Ons", icon, tooltip)
                : new GUIContent("Add-Ons", tooltip);

            Color prevColor = GUI.color;
            GUI.color = new Color(0.82f, 0.85f, 0.90f, 0.58f);
            GUILayout.Button(content, disabledMastheadBtnStyle, GUILayout.Width(104f), GUILayout.Height(34f));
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

            GUIStyle style = isActive ? activeToggleBtnStyle : GUI.skin.button;
            string label = string.IsNullOrEmpty(btn.Label) ? btn.Id : btn.Label;
            GUIContent content = btn.Icon != null
                ? new GUIContent(" " + label, btn.Icon, btn.Tooltip ?? string.Empty)
                : new GUIContent(label, btn.Tooltip ?? string.Empty);

            if (GUILayout.Button(content, style, GUILayout.MinWidth(96f), GUILayout.Height(34f)))
            {
                if (btn.OnClick != null)
                {
                    try { btn.OnClick(); }
                    catch (Exception ex) { Debug.LogWarning("[MC3Api] MenuButton OnClick error (" + btn.Id + "): " + ex.Message); }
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
            showModularGuide = false;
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
                    GUILayout.Label("Pick a mission template, customize parameters, then solicit KSP agency bids.", smallMutedStyle);
                }

                if (pendingCount > 0)
                {
                    GUILayout.Space(6f);
                    if (GUILayout.Button("Clear Queued Flags (" + pendingCount + ")", GUILayout.Width(175f), GUILayout.Height(26f)))
                        CustomContractRegistry.ClearAllPendingLegacyOffers();
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("UI Style...", GUILayout.Width(96f), GUILayout.Height(28f)))
                {
                    BodySelection.CloseIfOpen();
                    ContractBidWindow.Close();
                    showUiStyleWindow = true;
                }

                GUILayout.Space(6f);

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
                    GUILayout.Label("Quick Presets:", smallMutedStyle, GUILayout.Width(95f));
                    if (GUILayout.Button(string.Format("{0} Relay ({1})", lowOrbitCode, FormatPresetKm(lowAlt))))
                        ApplyComSatPreset(lowAlt, 0, bodyName + " Equatorial Relay");
                    if (GUILayout.Button(string.Format("{0} ({1})", highLabel, FormatPresetKm(highAlt))))
                        ApplyComSatPreset(highAlt, 0, bodyName + " High ComSat");
                    if (GUILayout.Button(string.Format("Polar ({0}, 90°)", FormatPresetKm(polarAlt))))
                        ApplyComSatPreset(polarAlt, 90, bodyName + " Polar Relay");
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
                            if (GUILayout.Button("<", GUILayout.Width(28f)))
                            {
                                comSatPhaseAnchorIdx = (comSatPhaseAnchorIdx - 1 + comSatAnchors.Count) % comSatAnchors.Count;
                                SyncComSatToPhaseAnchor(comSatAnchors[comSatPhaseAnchorIdx]);
                            }
                            OrbitingVesselTarget anchor = comSatAnchors[comSatPhaseAnchorIdx];
                            SaveInfo.comSatAnchorPersistentId = anchor.PersistentId;
                            SaveInfo.comSatAnchorName = anchor.Name;
                            GUILayout.Label(string.Format("{0} (~{1:N0} km, {2:0.#}°)", anchor.Name, anchor.OrbitAltMeters / 1000.0, anchor.ExactInclinationDeg), valueLabelStyle);
                            if (GUILayout.Button(">", GUILayout.Width(28f)))
                            {
                                comSatPhaseAnchorIdx = (comSatPhaseAnchorIdx + 1) % comSatAnchors.Count;
                                SyncComSatToPhaseAnchor(comSatAnchors[comSatPhaseAnchorIdx]);
                            }
                        }
                        DrawPhaseSpacingPresets(ref SaveInfo.comSatPhaseDeg);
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
                    if (GUILayout.Button("7-Day Visit"))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.RoundTrip);
                        SaveInfo.crewAmount = 2;
                        SaveInfo.crewTime = SecondsPerKerbinDay * 7.0;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    if (GUILayout.Button("Staff Station"))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.OneWayDelivery);
                        SaveInfo.crewAmount = 3;
                        SaveInfo.crewTime = 0;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    if (GUILayout.Button("ISS Handover (3)"))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.CrewRotation);
                        SaveInfo.crewAmount = 3;
                        SaveInfo.crewTime = SecondsPerKerbinDay;
                        SaveInfo.transferTouristTrue = false;
                        SaveInfo.transferTouristAmount = 0;
                    }
                    if (GUILayout.Button("VIP Visit (+2)"))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.RoundTrip);
                        SaveInfo.crewAmount = 1;
                        SaveInfo.crewTime = SecondsPerKerbinDay * 5.0;
                        SaveInfo.transferTouristTrue = true;
                        SaveInfo.transferTouristAmount = 2;
                    }
                }
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Mission Type & Target Station", sectionTitleStyle);

                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Mission Type:", mutedLabelStyle, GUILayout.Width(95f));
                    if (GUILayout.Button("Round-Trip Visit",
                        SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.RoundTrip ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.RoundTrip);
                    }
                    if (GUILayout.Button("One-Way Delivery",
                        SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.OneWayDelivery);
                    }
                    if (GUILayout.Button("Crew Rotation",
                        SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.CrewRotation ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SetCrewTransferMode(SaveInfo.CrewTransferMode.CrewRotation);
                    }
                }

                string modeSummary;
                if (SaveInfo.crewTransferMode == SaveInfo.CrewTransferMode.OneWayDelivery)
                    modeSummary = "Launch fresh crew to staff the station or base—completes on arrival with no return trip.";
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
                    if (GUILayout.Button("-", GUILayout.Width(36f)))
                        SaveInfo.crewAmount = Math.Max(minCrew, SaveInfo.crewAmount - 1);
                    GUILayout.Label(SaveInfo.crewAmount.ToString(), valueLabelStyle, GUILayout.Width(36f));
                    if (GUILayout.Button("+", GUILayout.Width(36f)))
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
                        GUILayout.Label(durationValue, valueLabelStyle);
                    }
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("- Month")) SaveInfo.crewTime = Math.Max(0, SaveInfo.crewTime - SecondsPerKerbinMonth);
                        if (GUILayout.Button("- Day")) SaveInfo.crewTime = Math.Max(0, SaveInfo.crewTime - SecondsPerKerbinDay);
                        if (GUILayout.Button("+ Day")) SaveInfo.crewTime += SecondsPerKerbinDay;
                        if (GUILayout.Button("+ Month")) SaveInfo.crewTime += SecondsPerKerbinMonth;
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

        internal void DrawModularMissionFields()
        {
            SaveInfo.EnsureModularMissionDefaults();
            CelestialBody body = Tools.GetSafeBody(SaveInfo.ModularMissionBodyIDX);
            if (modularPresets == null)
                modularPresets = ModularMissionPresetStore.LoadAll();

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    showModularGuide ? "Modular Custom Mission — Player Guide" : "Build a custom 1–4 objective contract on one screen.",
                    smallMutedStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(showModularGuide ? "<- Back to Builder" : "How It Works / Guide...", GUILayout.Width(165f), GUILayout.Height(24f)))
                {
                    showModularGuide = !showModularGuide;
                    bodyScrollPos = Vector2.zero;
                }
            }
            GUILayout.Space(4f);

            if (showModularGuide)
            {
                DrawModularMissionGuide();
                return;
            }

            // 1. Saved User Presets (ConfigNode)
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Saved User Presets (PluginData/ModularMissionPresets.cfg)", sectionTitleStyle);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Preset Name:", mutedLabelStyle, GUILayout.Width(95f));
                    modularPresetName = GUILayout.TextField(modularPresetName ?? string.Empty, 40);
                    if (GUILayout.Button("Save Preset", GUILayout.Width(100f)))
                    {
                        ModularMissionPresetStore.SaveCurrent(modularPresetName);
                        modularPresets = ModularMissionPresetStore.LoadAll();
                        modularPresetIdx = Math.Max(0, modularPresets.FindIndex(p =>
                            string.Equals(p.Name, (modularPresetName ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)));
                        modularPresetStatus = "Saved preset '" + (modularPresetName ?? string.Empty).Trim() + "'.";
                    }
                }

                if (modularPresets.Count > 0)
                {
                    modularPresetIdx = Mathf.Clamp(modularPresetIdx, 0, modularPresets.Count - 1);
                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("<", GUILayout.Width(28f)))
                            modularPresetIdx = (modularPresetIdx - 1 + modularPresets.Count) % modularPresets.Count;
                        GUILayout.Label(modularPresets[modularPresetIdx].Name, valueLabelStyle);
                        if (GUILayout.Button(">", GUILayout.Width(28f)))
                            modularPresetIdx = (modularPresetIdx + 1) % modularPresets.Count;
                        if (GUILayout.Button("Load", GUILayout.Width(65f)))
                        {
                            ModularMissionPresetStore.Apply(modularPresets[modularPresetIdx]);
                            SyncNumericTextFields();
                            modularPresetStatus = "Loaded preset '" + modularPresets[modularPresetIdx].Name + "'.";
                        }
                        if (GUILayout.Button("Del", GUILayout.Width(50f)))
                        {
                            string delName = modularPresets[modularPresetIdx].Name;
                            ModularMissionPresetStore.Delete(delName);
                            modularPresets = ModularMissionPresetStore.LoadAll();
                            modularPresetIdx = 0;
                            modularPresetStatus = "Deleted preset '" + delName + "'.";
                        }
                    }
                }

                if (!string.IsNullOrEmpty(modularPresetStatus))
                    GUILayout.Label(modularPresetStatus, smallMutedStyle);
            }

            // 2. Destination & Mode
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Destination & Mission Mode", sectionTitleStyle);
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

                GUILayout.Space(6f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Mission Mode:", mutedLabelStyle, GUILayout.Width(100f));
                    if (GUILayout.Button("Flyby", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.ModularMode = SaveInfo.ModularMissionMode.Flyby;
                        SaveInfo.ModularUseOrbitHold = false;
                        if (SaveInfo.ModularScience != SaveInfo.ModularScienceType.StockScience)
                            SaveInfo.ModularScience = SaveInfo.ModularScienceType.None;
                        SaveInfo.ModularPlantFlag = false;
                        SaveInfo.ModularUseDocking = false;
                        SaveInfo.ModularTightOrbit = false;
                    }
                    if (GUILayout.Button("Orbit", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.ModularMode = SaveInfo.ModularMissionMode.Orbit;
                        SaveInfo.ModularPlantFlag = false;
                        if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec ||
                            SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample)
                            SaveInfo.ModularScience = SaveInfo.ModularScienceType.None;
                    }
                    if (GUILayout.Button("Landing", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Landing ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.ModularMode = SaveInfo.ModularMissionMode.Landing;
                        SaveInfo.ModularTightOrbit = false;
                        if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample)
                            SaveInfo.ModularScience = SaveInfo.ModularScienceType.None;
                    }
                    if (GUILayout.Button("Landing + Return", SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.ModularMode = SaveInfo.ModularMissionMode.LandingAndReturn;
                        SaveInfo.ModularReturnHome = false;
                        SaveInfo.ModularTightOrbit = false;
                    }
                }

                if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit || SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby)
                {
                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        string altLabel = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby ? "Max Flyby (m):" : "Target Orbit (m):";
                        GUILayout.Label(altLabel, mutedLabelStyle, GUILayout.Width(115f));
                        modularAltInput = GUILayout.TextField(modularAltInput ?? string.Empty, 12, GUILayout.Width(110f));
                        if (double.TryParse(modularAltInput, out double parsedAlt) && parsedAlt > 1000.0)
                            SaveInfo.ModularAltMeters = parsedAlt;
                        if (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit)
                        {
                            GUILayout.Space(10f);
                            GUILayout.Label(string.Format("Inc: {0:0}°", SaveInfo.ModularIncDeg), mutedLabelStyle, GUILayout.Width(60f));
                            SaveInfo.ModularIncDeg = Math.Round(GUILayout.HorizontalSlider((float)SaveInfo.ModularIncDeg, 0f, 90f));
                        }
                    }
                }
            }

            // 3. Toggleable Objectives (1 to 4 active)
            int objCount = SaveInfo.GetModularObjectiveCount();
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label(string.Format("Mission Objectives (Selected: {0} / 4)", objCount),
                    (objCount >= 1 && objCount <= 4) ? sectionTitleStyle : warningStyle);

                // Objective A: Orbit Hold Timer
                bool canAddMore = objCount < 4;
                bool isFlyby = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Flyby;
                GUI.enabled = !isFlyby && (SaveInfo.ModularUseOrbitHold || canAddMore);
                SaveInfo.ModularUseOrbitHold = GUILayout.Toggle(SaveInfo.ModularUseOrbitHold, " Orbit Hold Timer");
                GUI.enabled = true;
                if (SaveInfo.ModularUseOrbitHold)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        GUILayout.Label("Duration:", smallMutedStyle, GUILayout.Width(65f));
                        DrawModularDurationBtn("6h", 21600.0, ref SaveInfo.ModularOrbitHoldSeconds);
                        DrawModularDurationBtn("12h", 43200.0, ref SaveInfo.ModularOrbitHoldSeconds);
                        DrawModularDurationBtn("24h", 86400.0, ref SaveInfo.ModularOrbitHoldSeconds);
                        DrawModularDurationBtn("3d", 259200.0, ref SaveInfo.ModularOrbitHoldSeconds);
                    }
                }

                // Objective B: Satellite Spec & Frequency
                GUI.enabled = SaveInfo.ModularUseSatSpec || objCount < 4;
                SaveInfo.ModularUseSatSpec = GUILayout.Toggle(SaveInfo.ModularUseSatSpec, " Satellite Spec & Frequency Lock");
                GUI.enabled = true;
                if (SaveInfo.ModularUseSatSpec)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        string[] satTypes = { "Communication", "Navigation", "Weather", "Research" };
                        for (int i = 0; i < satTypes.Length; i++)
                        {
                            string st = satTypes[i];
                            if (GUILayout.Button(st, SaveInfo.ModularSatType == st ? activeToggleBtnStyle : GUI.skin.button))
                                SaveInfo.ModularSatType = st;
                        }
                    }
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        GUILayout.Label(string.Format("Freq: {0:0.0} MHz", SaveInfo.ModularSatFreq), smallMutedStyle, GUILayout.Width(105f));
                        if (GUILayout.Button("-10", GUILayout.Width(42f))) SaveInfo.ModularSatFreq = Math.Max(10f, SaveInfo.ModularSatFreq - 10f);
                        if (GUILayout.Button("+10", GUILayout.Width(42f))) SaveInfo.ModularSatFreq = Math.Min(990f, SaveInfo.ModularSatFreq + 10f);
                        GUILayout.FlexibleSpace();
                    }
                }

                // Objective C: Science Scan / Sample
                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Science:", mutedLabelStyle, GUILayout.Width(65f));
                    bool sciActive = SaveInfo.ModularScience != SaveInfo.ModularScienceType.None;
                    if (GUILayout.Button("None", !sciActive ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.None;

                    GUI.enabled = sciActive || objCount < 4;
                    if (GUILayout.Button("Stock Sci", SaveInfo.ModularScience == SaveInfo.ModularScienceType.StockScience ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.StockScience;

                    GUI.enabled = !isFlyby && (sciActive || objCount < 4);
                    if (GUILayout.Button("Ionization", SaveInfo.ModularScience == SaveInfo.ModularScienceType.OrbitalIonization ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.OrbitalIonization;

                    GUI.enabled = !isFlyby && (sciActive || objCount < 4) && SaveInfo.ModularMode != SaveInfo.ModularMissionMode.Orbit;
                    if (GUILayout.Button("Mass Spec", SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.LanderMassSpec;

                    GUI.enabled = (sciActive || objCount < 4) && SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn && (body == null || !body.isHomeWorld);
                    if (GUILayout.Button("Sample Return", SaveInfo.ModularScience == SaveInfo.ModularScienceType.SurfaceSample ? activeToggleBtnStyle : GUI.skin.button))
                        SaveInfo.ModularScience = SaveInfo.ModularScienceType.SurfaceSample;
                    GUI.enabled = true;
                }
                if (SaveInfo.ModularScience == SaveInfo.ModularScienceType.OrbitalIonization ||
                    SaveInfo.ModularScience == SaveInfo.ModularScienceType.LanderMassSpec)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        GUILayout.Label("Scan Time:", smallMutedStyle, GUILayout.Width(70f));
                        DrawModularDurationBtn("30m", 1800.0, ref SaveInfo.ModularScienceSeconds);
                        DrawModularDurationBtn("1h", 3600.0, ref SaveInfo.ModularScienceSeconds);
                        DrawModularDurationBtn("3h", 10800.0, ref SaveInfo.ModularScienceSeconds);
                    }
                }

                // Objective D: Crew / Probe & Tourists (Crewed and Tourists can be toggled independently or combined; clicking an active button unselects just that type)
                // Note: Found it limiting that only one crew/passenger type could be picked; future expansion could include specific crew roles (Scientists, Engineers, Pilots).
                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Crew:", mutedLabelStyle, GUILayout.Width(65f));
                    bool isUncrewed = SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.UncrewedProbe;
                    bool isCrewed = SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Crewed;
                    bool isTourists = SaveInfo.ModularUseTourists;
                    bool anyCrewActive = isUncrewed || isCrewed || isTourists;

                    if (GUILayout.Button("Any", !anyCrewActive ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.Any;
                        SaveInfo.ModularUseTourists = false;
                    }

                    GUI.enabled = isUncrewed || (!isCrewed && !isTourists && objCount < 4) || ((isCrewed || isTourists) && objCount <= 4);
                    if (GUILayout.Button("Uncrewed", isUncrewed ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        if (isUncrewed)
                            SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.Any;
                        else
                        {
                            SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.UncrewedProbe;
                            SaveInfo.ModularUseTourists = false;
                            SaveInfo.ModularPlantFlag = false;
                        }
                    }

                    GUI.enabled = isCrewed || objCount < 4 || isUncrewed;
                    if (GUILayout.Button("Crewed", isCrewed ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        SaveInfo.ModularCrew = isCrewed
                            ? SaveInfo.ModularCrewMode.Any
                            : SaveInfo.ModularCrewMode.Crewed;
                    }

                    GUI.enabled = isTourists || objCount < 4 || isUncrewed;
                    if (GUILayout.Button("Tourists", isTourists ? activeToggleBtnStyle : GUI.skin.button))
                    {
                        if (isTourists)
                            SaveInfo.ModularUseTourists = false;
                        else
                        {
                            if (isUncrewed)
                                SaveInfo.ModularCrew = SaveInfo.ModularCrewMode.Any;
                            SaveInfo.ModularUseTourists = true;
                        }
                    }
                    GUI.enabled = true;
                }
                if (SaveInfo.ModularCrew == SaveInfo.ModularCrewMode.Crewed)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        GUILayout.Label("Crew Count:", smallMutedStyle, GUILayout.Width(90f));
                        if (GUILayout.Button("-", GUILayout.Width(32f)))
                            SaveInfo.ModularCrewCount = Math.Max(1, SaveInfo.ModularCrewCount - 1);
                        GUILayout.Label(SaveInfo.ModularCrewCount.ToString(), valueLabelStyle, GUILayout.Width(28f));
                        if (GUILayout.Button("+", GUILayout.Width(32f)))
                            SaveInfo.ModularCrewCount = Math.Min(6, SaveInfo.ModularCrewCount + 1);
                        GUILayout.FlexibleSpace();
                    }
                }
                if (SaveInfo.ModularUseTourists)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        GUILayout.Label("Tourist Count:", smallMutedStyle, GUILayout.Width(90f));
                        if (GUILayout.Button("-", GUILayout.Width(32f)))
                            SaveInfo.ModularTouristCount = Math.Max(1, SaveInfo.ModularTouristCount - 1);
                        GUILayout.Label(SaveInfo.ModularTouristCount.ToString(), valueLabelStyle, GUILayout.Width(28f));
                        if (GUILayout.Button("+", GUILayout.Width(32f)))
                            SaveInfo.ModularTouristCount = Math.Min(6, SaveInfo.ModularTouristCount + 1);
                        GUILayout.FlexibleSpace();
                    }
                }

                // Objective E: Plant a Flag (Stock)
                bool canPlantFlag = (SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Landing ||
                                     SaveInfo.ModularMode == SaveInfo.ModularMissionMode.LandingAndReturn) &&
                                    SaveInfo.ModularCrew != SaveInfo.ModularCrewMode.UncrewedProbe &&
                                    (body == null || !body.isHomeWorld);
                GUILayout.Space(2f);
                GUI.enabled = canPlantFlag && (SaveInfo.ModularPlantFlag || objCount < 4);
                SaveInfo.ModularPlantFlag = GUILayout.Toggle(SaveInfo.ModularPlantFlag, " Plant a Flag (Stock)");
                GUI.enabled = true;

                // Objective E2: Return Home (Land & Recover on Kerbin — great for Apollo 8 Flyby/Orbit + Return)
                // Disabled for LandingAndReturn (already returns) and home-world missions (already on Kerbin).
                bool canReturnHome = SaveInfo.ModularMode != SaveInfo.ModularMissionMode.LandingAndReturn &&
                                     (body == null || !body.isHomeWorld);
                if (!canReturnHome && SaveInfo.ModularReturnHome)
                    SaveInfo.ModularReturnHome = false;
                GUILayout.Space(2f);
                GUI.enabled = canReturnHome && (SaveInfo.ModularReturnHome || objCount < 4);
                SaveInfo.ModularReturnHome = GUILayout.Toggle(SaveInfo.ModularReturnHome, " Return Home (Land & Recover on Kerbin)");
                GUI.enabled = true;

                // Objective F: Orbital Docking (Existing Station/Base or 2-Launch Rendezvous)
                bool dockingUnlocked = SaveInfo.IsDockingPortUnlocked();
                if (!dockingUnlocked && SaveInfo.ModularUseDocking)
                    SaveInfo.ModularUseDocking = false;

                GUILayout.Space(2f);
                GUI.enabled = dockingUnlocked && !isFlyby && (SaveInfo.ModularUseDocking || objCount < 4);
                SaveInfo.ModularUseDocking = GUILayout.Toggle(SaveInfo.ModularUseDocking, " Orbital Docking (Station/Base or 2-Launch)");
                GUI.enabled = true;
                if (!dockingUnlocked)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        GUILayout.Label("Locked: Research a Docking Port in R&D first (e.g. Miniaturization).", warningStyle);
                    }
                }
                if (SaveInfo.ModularUseDocking)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        if (GUILayout.Button("Existing Target", !SaveInfo.ModularDockTwoLaunch ? activeToggleBtnStyle : GUI.skin.button))
                            SaveInfo.ModularDockTwoLaunch = false;
                        if (GUILayout.Button("2-Launch Rendezvous", SaveInfo.ModularDockTwoLaunch ? activeToggleBtnStyle : GUI.skin.button))
                            SaveInfo.ModularDockTwoLaunch = true;
                    }

                    if (!SaveInfo.ModularDockTwoLaunch)
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Space(20f);
                            if (vessels.Count == 0)
                            {
                                SaveInfo.ModularDockVesselId = string.Empty;
                                SaveInfo.ModularDockVesselName = "None Loaded";
                                GUILayout.Label("No Stations or Bases in flight (use 2-Launch Rendezvous instead!).", warningStyle);
                            }
                            else
                            {
                                modularDockVesselIdx = Mathf.Clamp(modularDockVesselIdx, 0, vessels.Count - 1);
                                if (GUILayout.Button("<", GUILayout.Width(28f)))
                                    modularDockVesselIdx = (modularDockVesselIdx - 1 + vessels.Count) % vessels.Count;
                                SupplyVesselList dockTarget = vessels[modularDockVesselIdx];
                                SaveInfo.ModularDockVesselId = dockTarget.vesselId;
                                SaveInfo.ModularDockVesselName = dockTarget.vesselName;
                                string bName = dockTarget.body != null ? dockTarget.body.bodyName : "?";
                                GUILayout.Label(string.Format("{0} ({1})", dockTarget.vesselName, bName), valueLabelStyle);
                                if (GUILayout.Button(">", GUILayout.Width(28f)))
                                    modularDockVesselIdx = (modularDockVesselIdx + 1) % vessels.Count;
                            }
                        }
                    }
                    else
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Space(20f);
                            GUILayout.Label("Launch 2 separate vessels after accepting & dock in orbit of target body.", smallMutedStyle);
                        }
                    }

                    if (!SaveInfo.IsRcsUnlocked())
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Space(20f);
                            GUILayout.Label("Tip: RCS thrusters aren't unlocked in R&D yet — docking without RCS is possible, just tricky!", warningStyle);
                        }
                    }
                }

                // Objective G: EVA Attach Part (Stock ConstructionParameter)
                // Requires a crewed non-Flyby mission so a Kerbal can EVA and attach the part in orbit/landed.
                bool canEvaAttach = !isFlyby && SaveInfo.ModularCrew != SaveInfo.ModularCrewMode.UncrewedProbe;
                if (!canEvaAttach && SaveInfo.ModularUseEvaAttach)
                    SaveInfo.ModularUseEvaAttach = false;
                GUILayout.Space(2f);
                GUI.enabled = canEvaAttach && (SaveInfo.ModularUseEvaAttach || objCount < 4);
                bool prevEvaAttach = SaveInfo.ModularUseEvaAttach;
                SaveInfo.ModularUseEvaAttach = GUILayout.Toggle(SaveInfo.ModularUseEvaAttach, " EVA Attach Part on Orbiting Vessel (Stock)");
                GUI.enabled = true;
                if (SaveInfo.ModularUseEvaAttach && !prevEvaAttach && orbitingTargets.Count > 0)
                {
                    modularEvaVesselIdx = Mathf.Clamp(modularEvaVesselIdx, 0, orbitingTargets.Count - 1);
                    SyncModularOrbitToTarget(orbitingTargets[modularEvaVesselIdx]);
                }
                if (SaveInfo.ModularUseEvaAttach)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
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
                            if (GUILayout.Button("<", GUILayout.Width(28f)))
                            {
                                modularEvaVesselIdx = (modularEvaVesselIdx - 1 + orbitingTargets.Count) % orbitingTargets.Count;
                                vesselChanged = true;
                            }
                            OrbitingVesselTarget evaTarget = orbitingTargets[modularEvaVesselIdx];
                            if (vesselChanged)
                                SyncModularOrbitToTarget(evaTarget);
                            SaveInfo.ModularEvaVesselPersistentId = evaTarget.PersistentId;
                            SaveInfo.ModularEvaVesselName = evaTarget.Name;
                            string ebName = evaTarget.Body != null ? evaTarget.Body.bodyName : "?";
                            GUILayout.Label(string.Format("{0} ({1})", evaTarget.Name, ebName), valueLabelStyle);
                            if (GUILayout.Button(">", GUILayout.Width(28f)))
                            {
                                modularEvaVesselIdx = (modularEvaVesselIdx + 1) % orbitingTargets.Count;
                                SyncModularOrbitToTarget(orbitingTargets[modularEvaVesselIdx]);
                            }
                        }
                    }

                    List<KeyValuePair<string, string>> evaParts = GetUnlockedEvaParts();
                    if (evaParts.Count > 0)
                    {
                        modularEvaPartIdx = Mathf.Clamp(modularEvaPartIdx, 0, evaParts.Count - 1);
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Space(20f);
                            GUILayout.Label("Attach Part:", smallMutedStyle, GUILayout.Width(75f));
                            if (GUILayout.Button("<", GUILayout.Width(28f)))
                                modularEvaPartIdx = (modularEvaPartIdx - 1 + evaParts.Count) % evaParts.Count;
                            SaveInfo.ModularEvaPartName = evaParts[modularEvaPartIdx].Key;
                            GUILayout.Label(evaParts[modularEvaPartIdx].Value, valueLabelStyle);
                            if (GUILayout.Button(">", GUILayout.Width(28f)))
                                modularEvaPartIdx = (modularEvaPartIdx + 1) % evaParts.Count;
                        }
                    }
                }

                // Objective H: Constellation Phasing (Circular Anchor Probe/Relay)
                bool isOrbitMode = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit;
                List<OrbitingVesselTarget> phaseAnchors = GetCircularPhaseAnchors(body);
                if (!isOrbitMode && SaveInfo.ModularUsePhase)
                    SaveInfo.ModularUsePhase = false;
                GUILayout.Space(2f);
                GUI.enabled = isOrbitMode && (SaveInfo.ModularUsePhase || (objCount < 4 && phaseAnchors.Count > 0));
                bool prevModularPhase = SaveInfo.ModularUsePhase;
                SaveInfo.ModularUsePhase = GUILayout.Toggle(SaveInfo.ModularUsePhase, " Constellation Phasing (Circular Anchor, 15m Lock)");
                GUI.enabled = true;
                if (SaveInfo.ModularUsePhase && !prevModularPhase && phaseAnchors.Count > 0)
                {
                    modularPhaseAnchorIdx = Mathf.Clamp(modularPhaseAnchorIdx, 0, phaseAnchors.Count - 1);
                    SyncModularToPhaseAnchor(phaseAnchors[modularPhaseAnchorIdx]);
                }
                if (SaveInfo.ModularUsePhase)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Space(20f);
                        if (phaseAnchors.Count == 0)
                        {
                            SaveInfo.ModularPhaseAnchorPersistentId = 0;
                            SaveInfo.ModularPhaseAnchorName = "None Loaded";
                            GUILayout.Label(string.Format("No circular Probe/Relay satellites (ecc <= 0.03) orbiting {0}.", body != null ? body.bodyName : "Target"), warningStyle);
                        }
                        else
                        {
                            modularPhaseAnchorIdx = Mathf.Clamp(modularPhaseAnchorIdx, 0, phaseAnchors.Count - 1);
                            if (GUILayout.Button("<", GUILayout.Width(28f)))
                            {
                                modularPhaseAnchorIdx = (modularPhaseAnchorIdx - 1 + phaseAnchors.Count) % phaseAnchors.Count;
                                SyncModularToPhaseAnchor(phaseAnchors[modularPhaseAnchorIdx]);
                            }
                            OrbitingVesselTarget anchor = phaseAnchors[modularPhaseAnchorIdx];
                            SaveInfo.ModularPhaseAnchorPersistentId = anchor.PersistentId;
                            SaveInfo.ModularPhaseAnchorName = anchor.Name;
                            GUILayout.Label(string.Format("{0} (~{1:N0} km, {2:0.#}°)", anchor.Name, anchor.OrbitAltMeters / 1000.0, anchor.ExactInclinationDeg), valueLabelStyle);
                            if (GUILayout.Button(">", GUILayout.Width(28f)))
                            {
                                modularPhaseAnchorIdx = (modularPhaseAnchorIdx + 1) % phaseAnchors.Count;
                                SyncModularToPhaseAnchor(phaseAnchors[modularPhaseAnchorIdx]);
                            }
                        }
                    }
                    if (phaseAnchors.Count > 0)
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Space(20f);
                            DrawPhaseSpacingPresets(ref SaveInfo.ModularPhaseDeg);
                        }
                    }
                }

                // Objective I: Optional Repair Panel Bonus
                GUILayout.Space(2f);
                GUI.enabled = SaveInfo.ModularRepairBonus || objCount < 4;
                SaveInfo.ModularRepairBonus = GUILayout.Toggle(SaveInfo.ModularRepairBonus, " Optional Repair Panel Bonus");
                GUI.enabled = true;

                // External Add-On Modular Objectives (registered via MC3Api)
                IReadOnlyList<MC3ModularModule> extModules = MC3Api.GetRegisteredModularModules();
                for (int i = 0; i < extModules.Count; i++)
                {
                    MC3ModularModule mod = extModules[i];
                    if (!MC3Api.SafeIsAvailable(mod, body, SaveInfo.ModularMode))
                        continue;

                    bool enabled = MC3Api.SafeIsEnabled(mod);
                    GUILayout.Space(2f);
                    GUI.enabled = enabled || objCount < 4;
                    string label = " " + (string.IsNullOrEmpty(mod.DisplayName) ? mod.Id : mod.DisplayName);
                    bool nextEnabled = GUILayout.Toggle(enabled, label);
                    GUI.enabled = true;

                    if (nextEnabled != enabled)
                    {
                        MC3Api.SafeSetEnabled(mod, nextEnabled);
                        enabled = nextEnabled;
                    }

                    if (enabled && mod.DrawConfigUI != null)
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Space(20f);
                            using (new GUILayout.VerticalScope())
                            {
                                try { mod.DrawConfigUI(body, SaveInfo.ModularMode); }
                                catch (Exception ex) { Debug.LogWarning("[MC3Api] Modular DrawConfigUI error (" + mod.Id + "): " + ex.Message); }
                            }
                        }
                    }
                }
            }

            // 4. Challenge Modifiers
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Challenge Modifiers (Payout Multipliers)", sectionTitleStyle);
                if (SaveInfo.ModularUseEvaAttach && SaveInfo.ModularTightOrbit)
                    SaveInfo.ModularTightOrbit = false;
                GUI.enabled = SaveInfo.ModularMode == SaveInfo.ModularMissionMode.Orbit && !SaveInfo.ModularUseEvaAttach;
                SaveInfo.ModularTightOrbit = GUILayout.Toggle(SaveInfo.ModularTightOrbit, " Tight Orbit Tolerance (+25% Funds/Rep)");
                GUI.enabled = true;
                SaveInfo.ModularRushDeadline = GUILayout.Toggle(SaveInfo.ModularRushDeadline, " Rush Deadline (+20% Funds/Rep, 0.5x Deadline)");
                SaveInfo.ModularOverCapacityBonus = GUILayout.Toggle(SaveInfo.ModularOverCapacityBonus, " Over-Capacity Bonus (Extra Crew Seats)");
            }

            DrawTitleDescSection(
                ref SaveInfo.ModularMissionName,
                ref SaveInfo.ModularMissionDesc);
        }

        private void DrawModularDurationBtn(string label, double seconds, ref double targetField)
        {
            bool active = Math.Abs(targetField - seconds) < 1.0;
            if (GUILayout.Button(label, active ? activeToggleBtnStyle : GUI.skin.button))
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
                DrawPhasePresetBtn("180° (2-Sat)", 180.0, ref phaseDeg);
                DrawPhasePresetBtn("120° Ahead", 120.0, ref phaseDeg);
                DrawPhasePresetBtn("120° Behind", -120.0, ref phaseDeg);
                DrawPhasePresetBtn("90° Ahead", 90.0, ref phaseDeg);
                DrawPhasePresetBtn("90° Behind", -90.0, ref phaseDeg);
            }
        }

        private void DrawPhasePresetBtn(string label, double targetDeg, ref double phaseDeg)
        {
            bool active = Math.Abs(phaseDeg - targetDeg) < 0.5;
            if (GUILayout.Button(label, active ? activeToggleBtnStyle : GUI.skin.button))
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
                    "• Flyby: Pass between the safe minimum altitude and your Max Flyby altitude.\n" +
                    "• Orbit: Reach stable orbit around the target body (required for Orbit Hold & Tight Orbit).\n" +
                    "• Landing: Touch down safely on any solid surface body.\n" +
                    "• Landing + Return: Land on the target body and return safely to Kerbin (required for Sample Return).",
                    mutedLabelStyle);
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("2. Objectives (Pick 1 to 4 Mix-and-Match Goals)", sectionTitleStyle);
                GUILayout.Label(
                    "• Orbit Hold Timer: Stay in orbit of the target body for 6h–3d (Orbit mode).\n" +
                    "• Satellite Spec & Freq Lock: Attach a Probe Core with MC Satellite Panel, match Type & Frequency, and transmit.\n" +
                    "• Stock Sci: Complete any stock KSP science experiment (Space in Flyby/Orbit, Surface in Landing).\n" +
                    "• Ionization / Mass Spec / Sample Return: MCE orbital scan, lander scan, or recovered surface sample.\n" +
                    "• Crew / Tourists / Uncrewed: Require 0 crew (Probe), 1–6 Kerbals, or 1–6 VIP Tourists (with Kerbin return).\n" +
                    "• Plant a Flag (Stock): Plant a flag on a non-home solid body (crewed Landing modes).\n" +
                    "• Return Home (Land & Recover on Kerbin): Add a safe Kerbin return/recovery to Flyby, Orbit, or Landing missions.\n" +
                    "• EVA Attach Part (Stock): Pick an orbiting satellite/station and EVA-attach a part with an Engineer.\n" +
                    "• Dock with Station / Base or 2-Launch Rendezvous: Dock with an existing Station/Base, OR launch 2 separate vessels after accepting and dock them in orbit (Gemini-style; single-launch redocking won't count).\n" +
                    "• Optional Repair Panel Bonus: Bring an MCE Repair Panel for extra Funds (when unlocked).",
                    mutedLabelStyle);
            }

            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("3. Challenge Modifiers & Presets", sectionTitleStyle);
                GUILayout.Label(
                    "• Tight Orbit Tolerance (+25% Funds/Rep): Enforces tight Apoapsis/Periapsis & Inclination windows (Orbit mode).\n" +
                    "• Rush Deadline (+20% Funds/Rep): Cuts contract deadline in half for faster payouts.\n" +
                    "• Over-Capacity Bonus: Bringing extra crew seats beyond mission requirements pays bonus Funds & Rep.\n" +
                    "• Saved User Presets: Save your favorite setups to PluginData/ModularMissionPresets.cfg and reload them anytime.",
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
