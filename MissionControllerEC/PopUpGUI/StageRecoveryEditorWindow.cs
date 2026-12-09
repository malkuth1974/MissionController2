using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClickThroughFix;
using KSP.UI.Screens;
using ToolbarControl_NS;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Modernized HAB (VAB/SPH) Stage Recovery Planner with an interactive top-to-bottom
    /// Ship Separation Stack, 3D editor part highlighting, launch-cost rollup, and a focused
    /// "What Does This Stage Need?" checklist per selected stage.
    /// </summary>
    internal class StageRecoveryEditorWindow : MonoBehaviour
    {
        private const float MainWindowWidth = 830f;
        private const float StackColumnWidth = 295f;
        private const float OutcomeArtSize = 76f;
        private const int MainWindowId = 48291737;

        private static StageRecoveryEditorWindow instance;
        private static Texture2D windowBgTex;
        private static Texture2D boxBgTex;
        private static Texture2D selectedBoxTex;
        private static Texture2D dividerTex;
        private static Texture2D parachuteArtTex;
        private static Texture2D poweredArtTex;
        private static Texture2D lostArtTex;
        private static bool outcomeArtLoaded;
        private static Rect mainRect = new Rect(30f, 65f, MainWindowWidth, 650f);
        private static float simulatedFuelPercent = 0f;
        private static bool simulateOrbitalMode = false;
        private static bool highlightOnRocket = true;

        private ToolbarControl toolbarButton;
        private bool showRequirementsPopup;
        private bool showHistoryPopup;
        private bool showGuidePopup;
        private bool showUiStylePopup;
        private readonly RecoveryHistoryUI historyUI = new RecoveryHistoryUI();
        private StageRecoveryProgression progression;
        private List<StageRecoveryAssessment> stageAssessments = new List<StageRecoveryAssessment>();
        private readonly List<Part> highlightedParts = new List<Part>();
        private int selectedAssessmentIndex = 0;
        private double shipTotalCost;
        private Vector2 stackScrollPos;
        private Vector2 inspectorScrollPos;
        private Vector2 reqScrollPos;
        private Vector2 guideScrollPos;

        private bool stylesInitialized;
        private MceUiTheme lastStyleTheme;
        private GUIStyle windowStyle;
        private GUIStyle boxStyle;
        private GUIStyle selectedBoxStyle;
        private GUIStyle stageButtonStyle;
        private GUIStyle dividerStyle;
        private GUIStyle titleStyle;
        private GUIStyle smallHeaderStyle;
        private GUIStyle mutedStyle;
        private GUIStyle smallMutedStyle;
        private GUIStyle okStyle;
        private GUIStyle warnStyle;
        private GUIStyle lockedStyle;
        private GUIStyle infoStyle;
        private GUIStyle boldValueStyle;

        internal static bool IsOpen => instance != null;

        internal static void Open(ToolbarControl toolbarBtn)
        {
            if (HighLogic.LoadedScene != GameScenes.EDITOR)
                return;

            if (instance != null)
            {
                instance.toolbarButton = toolbarBtn;
                instance.RefreshAnalysis();
                return;
            }

            GameObject host = new GameObject("MCE_StageRecoveryEditorWindow");
            instance = host.AddComponent<StageRecoveryEditorWindow>();
            instance.toolbarButton = toolbarBtn;
            instance.RefreshAnalysis();
        }

        internal static void Close()
        {
            if (instance == null)
                return;

            StageRecoveryEditorWindow closing = instance;
            instance = null;
            closing.ClearHighlightedParts();

            if (closing.toolbarButton != null)
                closing.toolbarButton.SetFalse();

            Destroy(closing.gameObject);
        }

        private void Awake()
        {
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
            GameEvents.onEditorShipModified.Add(OnEditorShipModified);
            GameEvents.onEditorRestart.Add(OnEditorRestart);
            GameEvents.onEditorLoad.Add(OnEditorLoad);
        }

        private void OnDestroy()
        {
            ClearHighlightedParts();
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            GameEvents.onEditorShipModified.Remove(OnEditorShipModified);
            GameEvents.onEditorRestart.Remove(OnEditorRestart);
            GameEvents.onEditorLoad.Remove(OnEditorLoad);
            historyUI.DestroyTextures();
            if (instance == this)
                instance = null;
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            Close();
        }

        private void OnEditorShipModified(ShipConstruct ship)
        {
            RefreshAnalysis();
        }

        private void OnEditorRestart()
        {
            selectedAssessmentIndex = 0;
            RefreshAnalysis();
        }

        private void OnEditorLoad(ShipConstruct ship, CraftBrowserDialog.LoadType loadType)
        {
            selectedAssessmentIndex = 0;
            RefreshAnalysis();
        }

        private void RefreshAnalysis()
        {
            ClearHighlightedParts();
            progression = StageRecoveryEngine.GetProgressionStatus();
            ShipConstruct ship = EditorLogic.fetch != null ? EditorLogic.fetch.ship : null;
            shipTotalCost = StageRecoveryEngine.GetEditorShipTotalCost(ship);

            List<StageRecoveryAssessment> raw = StageRecoveryEngine.AnalyzeEditorShip(
                ship,
                simulatedFuelPercent / 100.0,
                simulateOrbitalMode);

            // Order top-to-bottom (lowest stage index near payload first, boosters below)
            stageAssessments = raw.OrderBy(a => a.Snapshot.StageNumber).ToList();

            if (stageAssessments.Count == 0)
            {
                selectedAssessmentIndex = 0;
                return;
            }

            if (selectedAssessmentIndex < 0 || selectedAssessmentIndex >= stageAssessments.Count)
                selectedAssessmentIndex = 0;

            ApplySelectedStageHighlight();
        }

        private StageRecoveryAssessment GetSelectedAssessment()
        {
            if (stageAssessments == null || stageAssessments.Count == 0)
                return null;

            int idx = Mathf.Clamp(selectedAssessmentIndex, 0, stageAssessments.Count - 1);
            return stageAssessments[idx];
        }

        private void SelectAssessment(int index)
        {
            selectedAssessmentIndex = index;
            ApplySelectedStageHighlight();
        }

        private void ApplySelectedStageHighlight()
        {
            ClearHighlightedParts();
            if (!highlightOnRocket)
                return;

            StageRecoveryAssessment selected = GetSelectedAssessment();
            if (selected == null || selected.Snapshot == null)
                return;

            Color c = selected.SelectedMethod == RecoveryMethod.PoweredLanding
                ? new Color(0.25f, 0.95f, 0.45f)
                : selected.SelectedMethod == RecoveryMethod.Parachute
                    ? new Color(1f, 0.80f, 0.20f)
                    : new Color(1f, 0.35f, 0.28f);

            List<Part> parts = selected.Snapshot.EditorParts;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p == null) continue;
                p.SetHighlightColor(c);
                p.SetHighlight(true, false);
                highlightedParts.Add(p);
            }
        }

        private void ClearHighlightedParts()
        {
            for (int i = 0; i < highlightedParts.Count; i++)
            {
                Part p = highlightedParts[i];
                if (p == null) continue;
                p.SetHighlightDefault();
                p.SetHighlight(false, false);
            }
            highlightedParts.Clear();
        }

        private void InitStyles()
        {
            // Rebuild GUIStyles whenever the active MceUiTheme changes so theme switches apply immediately.
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme)
                return;

            stylesInitialized = true;
            lastStyleTheme = theme;
            GUI.skin = theme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            windowBgTex = MakeSolidTex(windowBgTex, new Color(0.10f, 0.12f, 0.16f, 0.97f));
            boxBgTex = MakeSolidTex(boxBgTex, new Color(0.06f, 0.08f, 0.11f, 0.92f));
            selectedBoxTex = MakeSolidTex(selectedBoxTex, new Color(0.14f, 0.22f, 0.31f, 0.96f));
            dividerTex = MakeSolidTex(dividerTex, new Color(0.25f, 0.32f, 0.42f, 0.60f));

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

            stageButtonStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 11,
                padding = new RectOffset(8, 8, 6, 6)
            };

            dividerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.65f, 0.78f, 0.95f) }
            };

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                wordWrap = true
            };

            smallHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true
            };

            mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.84f, 0.88f, 0.93f) }
            };

            smallMutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.75f, 0.81f, 0.88f) }
            };

            okStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.42f, 0.95f, 0.55f) }
            };

            warnStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.82f, 0.25f) }
            };

            lockedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.45f, 0.35f) }
            };

            infoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.45f, 0.88f, 1f) }
            };

            boldValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };

            EnsureOutcomeTexturesLoaded();
        }

        private static void EnsureOutcomeTexturesLoaded()
        {
            if (outcomeArtLoaded)
                return;

            outcomeArtLoaded = true;
            parachuteArtTex = LoadOutcomeTexture("RecoveryParachute");
            poweredArtTex = LoadOutcomeTexture("RecoveryPowered");
            lostArtTex = LoadOutcomeTexture("RecoveryLost");
        }

        private static Texture2D LoadOutcomeTexture(string textureName)
        {
            if (GameDatabase.Instance != null)
            {
                Texture2D dbTex = GameDatabase.Instance.GetTexture("Missioncontroller/Resources/MCETextures/" + textureName, false);
                if (dbTex != null)
                    return dbTex;
            }

            try
            {
                string diskPath = Path.Combine(
                    KSPUtil.ApplicationRootPath ?? string.Empty,
                    "GameData", "Missioncontroller", "Resources", "MCETextures", textureName + ".png");
                if (File.Exists(diskPath))
                {
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(File.ReadAllBytes(diskPath));
                    tex.wrapMode = TextureWrapMode.Clamp;
                    return tex;
                }
            }
            catch
            {
                // Ignore disk fallback failures cleanly; text layout still works without thumbnails.
            }

            return null;
        }

        private static Texture2D MakeSolidTex(Texture2D existing, Color color)
        {
            if (existing != null)
                return existing;

            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            InitStyles();
            GUI.skin = ContractBuilderVisuals.CurrentUiTheme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            if (progression == null)
                RefreshAnalysis();

            // Swap the active view inline inside the same window rect (Tech & Rules, History, Guide, UI Style, or main Planner).
            GUI.WindowFunction windowFn = showRequirementsPopup
                ? (GUI.WindowFunction)DrawRequirementsView
                : (showHistoryPopup
                    ? (GUI.WindowFunction)DrawHistoryView
                    : (showGuidePopup
                        ? (GUI.WindowFunction)DrawGuideView
                        : (showUiStylePopup ? (GUI.WindowFunction)DrawUiStyleView : DrawMainWindow)));
            string windowTitle = showRequirementsPopup
                ? "Mission Controller — Stage Recovery Tech & Rules"
                : (showHistoryPopup
                    ? "Mission Controller — Stage Recovery History"
                    : (showGuidePopup
                        ? "Mission Controller — Stage Recovery Guide"
                        : (showUiStylePopup ? "Mission Controller — UI Style" : "Mission Controller — HAB Stage Recovery Planner")));

            mainRect = ClickThruBlocker.GUILayoutWindow(
                MainWindowId,
                mainRect,
                windowFn,
                windowTitle,
                windowStyle,
                GUILayout.Width(MainWindowWidth));
        }

        private void DrawMainWindow(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                DrawTopBanner();
                GUILayout.Space(6f);

                using (new GUILayout.HorizontalScope(GUILayout.Height(430f)))
                {
                    DrawSeparationStackColumn();
                    GUILayout.Space(8f);
                    DrawStageInspectorColumn();
                }

                GUILayout.Space(6f);
                DrawFooter();
            }

            GUI.DragWindow();
        }

        private void DrawTopBanner()
        {
            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            bool recoveryEnabled = settings == null || settings.StageRecoveryEnabled;

            double totalRecoverable = stageAssessments.Sum(a => a.SelectedMethod != RecoveryMethod.None ? a.GroupNetRecovery : 0.0);
            double netLaunchCost = Math.Max(0.0, shipTotalCost - totalRecoverable);
            double recoveryPct = shipTotalCost > 1.0 ? (totalRecoverable / shipTotalCost) * 100.0 : 0.0;

            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(string.Format("Launch Cost: ${0:N0}", shipTotalCost), boldValueStyle, GUILayout.Width(175f));
                    GUILayout.Label(
                        string.Format("Est. Recovered: +${0:N0} ({1:0.#}%)", totalRecoverable, recoveryPct),
                        totalRecoverable > 0 ? okStyle : smallMutedStyle,
                        GUILayout.Width(240f));
                    GUILayout.Label(string.Format("Net Cost: ${0:N0}", netLaunchCost), infoStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Refresh", GUILayout.Width(76f), GUILayout.Height(24f)))
                        RefreshAnalysis();
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Chutes: " + (progression.ParachuteUnlocked ? "OK" : "LOCKED"), progression.ParachuteUnlocked ? okStyle : lockedStyle, GUILayout.Width(96f));
                    GUILayout.Label("Powered: " + (progression.PoweredUnlocked ? "OK" : "LOCKED"), progression.PoweredUnlocked ? okStyle : lockedStyle, GUILayout.Width(110f));
                    GUILayout.Label("Orbital: " + (progression.OrbitalDeorbitUnlocked ? "OK" : "LOCKED"), progression.OrbitalDeorbitUnlocked ? okStyle : lockedStyle, GUILayout.Width(98f));
                    GUILayout.Label("TPS: " + (progression.ThermalProtectionUnlocked ? "OK" : "BASIC"), progression.ThermalProtectionUnlocked ? okStyle : warnStyle, GUILayout.Width(82f));
                    GUILayout.Label(
                        string.Format("VAB Lv{0} • Pad Lv{1} • Radar Lv{2} • Tech {3}/{4}",
                            progression.VabLevel, progression.PadLevel, progression.TrackingLevel,
                            progression.RecoveryTechScore, progression.MaxTechScore),
                        smallMutedStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("History...", GUILayout.Width(84f), GUILayout.Height(22f)))
                    {
                        showHistoryPopup = true;
                        showRequirementsPopup = false;
                        showGuidePopup = false;
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Tech & Rules...", GUILayout.Width(112f), GUILayout.Height(22f)))
                    {
                        showRequirementsPopup = true;
                        showHistoryPopup = false;
                        showGuidePopup = false;
                        RefreshAnalysis();
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Guide...", GUILayout.Width(72f), GUILayout.Height(22f)))
                    {
                        showGuidePopup = true;
                        showHistoryPopup = false;
                        showRequirementsPopup = false;
                        guideScrollPos = Vector2.zero;
                    }
                }

                if (!recoveryEnabled)
                    GUILayout.Label("Warning: Stage Recovery is currently disabled in MCE Difficulty Settings.", warnStyle);

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(string.Format("Fuel Reserve Sim: {0:0}%", simulatedFuelPercent), boldValueStyle, GUILayout.Width(150f));
                    float newFuel = GUILayout.HorizontalSlider(simulatedFuelPercent, 0f, 100f, GUILayout.Width(145f));
                    if (Math.Abs(newFuel - simulatedFuelPercent) >= 0.5f)
                        SetFuelPercent(Mathf.Round(newFuel));

                    if (GUILayout.Button("0%", GUILayout.Width(34f))) SetFuelPercent(0f);
                    if (GUILayout.Button("10%", GUILayout.Width(36f))) SetFuelPercent(10f);
                    if (GUILayout.Button("15%", GUILayout.Width(36f))) SetFuelPercent(15f);
                    if (GUILayout.Button("25%", GUILayout.Width(36f))) SetFuelPercent(25f);
                    if (GUILayout.Button("50%", GUILayout.Width(36f))) SetFuelPercent(50f);

                    GUILayout.Space(8f);
                    bool newOrbital = GUILayout.Toggle(simulateOrbitalMode, " Orbital Re-entry");
                    if (newOrbital != simulateOrbitalMode)
                    {
                        simulateOrbitalMode = newOrbital;
                        RefreshAnalysis();
                    }
                }
            }
        }

        private void DrawSeparationStackColumn()
        {
            using (new GUILayout.VerticalScope(boxStyle, GUILayout.Width(StackColumnWidth)))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Ship Separation Stack", titleStyle);
                    GUILayout.FlexibleSpace();
                    bool newHighlight = GUILayout.Toggle(highlightOnRocket, " 3D Glow");
                    if (newHighlight != highlightOnRocket)
                    {
                        highlightOnRocket = newHighlight;
                        ApplySelectedStageHighlight();
                    }
                }

                GUILayout.Label("Click any separated stage below to highlight it on the rocket and inspect what it needs.", smallMutedStyle);
                GUILayout.Space(4f);

                stackScrollPos = GUILayout.BeginScrollView(stackScrollPos, GUILayout.Height(362f));

                // Top payload indicator
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    GUILayout.Label("PAYLOAD / UPPER CRAFT", smallHeaderStyle);
                    double droppedGross = stageAssessments.Sum(a => a.Snapshot.GroupGrossValue);
                    double payloadCost = Math.Max(0.0, shipTotalCost - droppedGross);
                    GUILayout.Label(string.Format("Retained upper vessel: ${0:N0}", payloadCost), smallMutedStyle);
                }

                if (stageAssessments.Count == 0)
                {
                    GUILayout.Space(6f);
                    using (new GUILayout.VerticalScope(boxStyle))
                    {
                        GUILayout.Label("No Decoupler Stages Found", warnStyle);
                        GUILayout.Label("Add a decoupler beneath your upper stage to preview booster separation & recovery.", smallMutedStyle);
                    }
                }
                else
                {
                    int currentSelectedIdx = Mathf.Clamp(selectedAssessmentIndex, 0, stageAssessments.Count - 1);
                    for (int i = 0; i < stageAssessments.Count; i++)
                    {
                        StageRecoveryAssessment eval = stageAssessments[i];
                        StageSnapshot snap = eval.Snapshot;
                        bool isSelected = i == currentSelectedIdx;

                        string sepLabel = snap.UnitCount > 1
                            ? string.Format("--- << SEPARATE STAGE {0} (x{1}) >> ---", snap.StageNumber, snap.UnitCount)
                            : string.Format("--- << SEPARATE STAGE {0} >> ---", snap.StageNumber);
                        GUILayout.Label(sepLabel, dividerStyle);

                        using (new GUILayout.VerticalScope(isSelected ? selectedBoxStyle : boxStyle))
                        {
                            using (new GUILayout.HorizontalScope())
                            {
                                string badge;
                                GUIStyle badgeStyle;
                                if (eval.SelectedMethod == RecoveryMethod.PoweredLanding)
                                {
                                    badge = string.Format("POWERED {0:0}%", eval.ActiveReliabilityPct);
                                    badgeStyle = okStyle;
                                }
                                else if (eval.SelectedMethod == RecoveryMethod.Parachute)
                                {
                                    badge = string.Format("CHUTES {0:0}%", eval.ActiveReliabilityPct);
                                    badgeStyle = warnStyle;
                                }
                                else
                                {
                                    badge = "LOST";
                                    badgeStyle = lockedStyle;
                                }

                                string stageTitle = snap.UnitCount > 1
                                    ? string.Format("{0} (x{1})", snap.StageLabel, snap.UnitCount)
                                    : snap.StageLabel;
                                GUILayout.Label(isSelected ? "> " + stageTitle : stageTitle, smallHeaderStyle);
                                GUILayout.FlexibleSpace();
                                GUILayout.Label(badge, badgeStyle);
                            }

                            GUILayout.Label(snap.PrimaryPartSummary, smallMutedStyle);

                            using (new GUILayout.HorizontalScope())
                            {
                                string costLabel = snap.UnitCount > 1
                                    ? string.Format("{0} parts ea  |  ${1:N0} total", snap.PartCount, snap.GroupGrossValue)
                                    : string.Format("{0} parts  |  ${1:N0}", snap.PartCount, snap.GrossValue);
                                GUILayout.Label(costLabel, smallMutedStyle);
                                GUILayout.FlexibleSpace();
                                GUILayout.Label(
                                    eval.SelectedMethod != RecoveryMethod.None
                                        ? string.Format("+${0:N0}", eval.GroupNetRecovery)
                                        : "$0 back",
                                    eval.SelectedMethod != RecoveryMethod.None ? okStyle : lockedStyle);
                            }

                            if (GUILayout.Button(isSelected ? "Inspecting This Stage" : "Select & Highlight Stage", GUILayout.Height(22f)))
                            {
                                SelectAssessment(i);
                            }
                        }
                    }
                }

                GUILayout.EndScrollView();
            }
        }

        private void DrawStageInspectorColumn()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                StageRecoveryAssessment eval = GetSelectedAssessment();
                if (eval == null)
                {
                    GUILayout.Label("Stage Requirements Inspector", titleStyle);
                    GUILayout.Space(8f);
                    GUILayout.Label(
                        "Build a multi-stage rocket with at least one decoupler, then click any stage on the left stack to inspect:\n\n" +
                        "• Exact part highlights on the 3D rocket\n" +
                        "• Parachute terminal velocity & count check\n" +
                        "• Powered SpaceX landing hardware & Δv check\n" +
                        "• Itemized recovery charges & net refund",
                        mutedStyle);
                    GUILayout.FlexibleSpace();
                    return;
                }

                StageSnapshot snap = eval.Snapshot;

                using (new GUILayout.HorizontalScope())
                {
                    string headerTitle = snap.UnitCount > 1
                        ? string.Format("{0} (x{1} Units) — {2} ({3} parts, {4:0.00}t ea)", snap.StageLabel, snap.UnitCount, snap.PrimaryPartSummary, snap.PartCount, snap.TotalMassTons)
                        : string.Format("{0} — {1} ({2} parts, {3:0.00}t land)", snap.StageLabel, snap.PrimaryPartSummary, snap.PartCount, snap.TotalMassTons);
                    GUILayout.Label(headerTitle, titleStyle);

                    if (snap.EditorTagModules.Count > 0)
                    {
                        GUILayout.FlexibleSpace();
                        string armLabel = snap.AutoDeorbitArmed ? "Orbital Auto: ARMED" : "Orbital Auto: Off";
                        if (GUILayout.Button(armLabel, snap.AutoDeorbitArmed ? okStyle : GUI.skin.button, GUILayout.Width(145f), GUILayout.Height(24f)))
                        {
                            bool nextArmed = !snap.AutoDeorbitArmed;
                            for (int i = 0; i < snap.EditorTagModules.Count; i++)
                                snap.EditorTagModules[i].autoDeorbitRecover = nextArmed;
                            RefreshAnalysis();
                        }
                    }
                }

                GUILayout.Space(4f);
                inspectorScrollPos = GUILayout.BeginScrollView(inspectorScrollPos, GUILayout.Height(374f));

                // Verdict Banner
                using (new GUILayout.VerticalScope(selectedBoxStyle))
                {
                    GUIStyle verdictStyle = eval.SelectedMethod == RecoveryMethod.PoweredLanding
                        ? okStyle
                        : eval.SelectedMethod == RecoveryMethod.Parachute
                            ? warnStyle
                            : lockedStyle;

                    using (new GUILayout.HorizontalScope())
                    {
                        if (eval.SelectedMethod == RecoveryMethod.None && lostArtTex != null)
                        {
                            DrawOutcomeArtwork(lostArtTex, true);
                            GUILayout.Space(8f);
                        }

                        using (new GUILayout.VerticalScope())
                        {
                            using (new GUILayout.HorizontalScope())
                            {
                                GUILayout.Label("Recovery Verdict: " + eval.MethodLabel, verdictStyle);
                                GUILayout.FlexibleSpace();
                                if (eval.SelectedMethod != RecoveryMethod.None)
                                {
                                    string netText = snap.UnitCount > 1
                                        ? string.Format("Est. Net: +${0:N0} (x{1} = +${2:N0})", eval.EstimatedNetRecovery, snap.UnitCount, eval.GroupNetRecovery)
                                        : string.Format("Est. Net: +${0:N0} ({1:0.#}%)", eval.EstimatedNetRecovery, eval.ActiveReliabilityPct);
                                    GUILayout.Label(netText, okStyle);
                                }
                                else
                                {
                                    GUILayout.Label("Stage Will Be Lost  ($0)", lockedStyle);
                                }
                            }

                            if (snap.UnitCount > 1)
                            {
                                GUILayout.Label(
                                    string.Format("Symmetry Group ({0} independent boosters): equip each unit separately.", snap.UnitCount),
                                    infoStyle);
                            }

                            // Bug Fix & Lesson: Warn in the VAB/SPH before launch if a decoupled stage has crew seats but no parachutes.
                            if (snap.CrewSeatCount > 0 && snap.ParachuteCount == 0)
                            {
                                GUILayout.Label(
                                    string.Format("WARNING: Stage has {0} crew seat(s) and NO parachutes — any Kerbal left aboard will be lost!", snap.CrewSeatCount),
                                    lockedStyle);
                            }

                            GUILayout.Label(eval.StatusReason, mutedStyle);
                        }
                    }
                }

                GUILayout.Space(4f);

                // Tile 1: Parachute Check
                DrawParachuteTile(snap, eval);
                GUILayout.Space(4f);

                // Tile 2: Powered SpaceX Check
                DrawPoweredTile(snap, eval);
                GUILayout.Space(4f);

                // Tile 3: Actionable "What Does This Stage Need?" Fixes & Cost Breakdown
                DrawFixChecklistAndCosts(snap, eval);

                GUILayout.EndScrollView();
            }
        }

        private static void DrawOutcomeArtwork(Texture2D tex, bool highlight)
        {
            if (tex == null)
                return;

            Color prevColor = GUI.color;
            GUI.color = highlight ? Color.white : new Color(0.60f, 0.64f, 0.72f, 0.85f);
            GUILayout.Label(tex, GUIStyle.none, GUILayout.Width(OutcomeArtSize), GUILayout.Height(OutcomeArtSize));
            GUI.color = prevColor;
        }

        private void DrawParachuteTile(StageSnapshot snap, StageRecoveryAssessment eval)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                bool techOk = progression.ParachuteUnlocked;
                bool hasChutes = snap.ParachuteCount > 0;
                bool speedOk = hasChutes && eval.TerminalVelocityMs <= StageRecoveryEngine.MaxSurvivableTerminalVelocityMs;

                using (new GUILayout.HorizontalScope())
                {
                    if (parachuteArtTex != null)
                    {
                        DrawOutcomeArtwork(parachuteArtTex, eval.CanAttemptParachute);
                        GUILayout.Space(8f);
                    }

                    using (new GUILayout.VerticalScope())
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Label("Option A: Parachute Recovery", smallHeaderStyle);
                            GUILayout.FlexibleSpace();
                            string status = !techOk ? "TECH LOCKED" : (eval.CanAttemptParachute ? "READY" : (hasChutes ? "TOO FAST" : "NO CHUTES"));
                            GUIStyle st = !techOk || !eval.CanAttemptParachute ? (eval.SelectedMethod == RecoveryMethod.PoweredLanding ? smallMutedStyle : lockedStyle) : okStyle;
                            GUILayout.Label(status, st);
                        }

                        GUILayout.Label(
                            string.Format("• Parachutes Attached: {0}   |   Est. Touchdown Speed: {1} (max {2:0.0} m/s, ideal <= {3:0.0} m/s)",
                                snap.ParachuteCount,
                                hasChutes ? string.Format("{0:0.0} m/s", eval.TerminalVelocityMs) : "N/A",
                                StageRecoveryEngine.MaxSurvivableTerminalVelocityMs,
                                StageRecoveryEngine.SafeTerminalVelocityMs),
                            mutedStyle);

                        if (snap.ParachuteCount > 0 && !speedOk)
                            GUILayout.Label("  -> Stage is too heavy for attached chutes. Add more radial/nose parachutes to drop below 11.5 m/s.", warnStyle);
                        else if (eval.CanAttemptParachute && !snap.IsOrbitalReentry)
                            GUILayout.Label("  -> Suborbital parachute stages need 0% fuel reserve.", smallMutedStyle);
                    }
                }
            }
        }

        private void DrawPoweredTile(StageSnapshot snap, StageRecoveryAssessment eval)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                bool techOk = progression.PoweredUnlocked;
                bool engineOk = snap.ControllableEngineCount > 0;
                bool twrOk = eval.LandingTwr >= StageRecoveryEngine.MinPoweredTwr;
                bool dvOk = eval.AvailableDeltaV >= eval.RequiredDeltaV;

                using (new GUILayout.HorizontalScope())
                {
                    if (poweredArtTex != null)
                    {
                        DrawOutcomeArtwork(poweredArtTex, eval.CanAttemptPowered);
                        GUILayout.Space(8f);
                    }

                    using (new GUILayout.VerticalScope())
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Label("Option B: Powered Landing (SpaceX)", smallHeaderStyle);
                            GUILayout.FlexibleSpace();
                            string status = !techOk ? "TECH LOCKED" : (eval.CanAttemptPowered ? "READY" : "MISSING ITEMS");
                            GUILayout.Label(status, eval.CanAttemptPowered ? okStyle : (techOk ? warnStyle : lockedStyle));
                        }

                        DrawCheckLine(snap.HasProbeCore, "Probe Core / Autonomous Control", snap.HasProbeCore ? "Probe core detected" : "Add a Probe Core (crewless command)");
                        DrawCheckLine(snap.LandingLegCount > 0, string.Format("Landing Legs ({0})", snap.LandingLegCount), snap.LandingLegCount > 0 ? "Touchdown gear present" : "Attach at least 1 Landing Leg");
                        DrawCheckLine(engineOk && twrOk, string.Format("Throttleable Engine & TWR ({0:0.00})", eval.LandingTwr),
                            !engineOk ? "Needs a throttleable liquid engine" : (twrOk ? "Above 1.15 TWR minimum" : "Increase engine thrust or lighten stage"));
                        DrawCheckLine(dvOk, string.Format("Landing Fuel Δv ({0:N0} / {1:N0} m/s)", eval.AvailableDeltaV, eval.RequiredDeltaV),
                            dvOk
                                ? string.Format("Min fuel reserve needed: ~{0:0.#}%", eval.MinFuelReservePercent)
                                : string.Format("Raise fuel slider above ~{0:0.#}% (or add fuel/smaller dry mass)", eval.MinFuelReservePercent));
                    }
                }
            }
        }

        private void DrawCheckLine(bool ok, string title, string detail)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(ok ? "[OK]" : "[X]", ok ? okStyle : lockedStyle, GUILayout.Width(38f));
                GUILayout.Label(title + " — " + detail, ok ? smallMutedStyle : mutedStyle);
            }
        }

        private void DrawFixChecklistAndCosts(StageSnapshot snap, StageRecoveryAssessment eval)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                if (eval.SelectedMethod != RecoveryMethod.None)
                {
                    GUILayout.Label(
                        snap.UnitCount > 1
                            ? string.Format("Itemized Recovery Payout & Fees (Per Unit, x{0} Total = +${1:N0})", snap.UnitCount, eval.GroupNetRecovery)
                            : "Itemized Recovery Payout & Fees",
                        smallHeaderStyle);
                    string unitValueLabel = snap.FuelCost >= 0.5
                        ? string.Format("Unit Value: ${0:N0} (Dry ${1:N0} + Fuel ${2:N0})", snap.GrossValue, snap.DryCost, snap.FuelCost)
                        : string.Format("Unit Value (Dry): ${0:N0}", snap.GrossValue);
                    string netLabel = eval.TotalCharges > snap.GrossValue
                        ? string.Format("+$0 (fees exceed value by ${0:N0})", eval.TotalCharges - Math.Round(snap.GrossValue, MidpointRounding.AwayFromZero))
                        : string.Format("+${0:N0}", eval.EstimatedNetRecovery);
                    GUILayout.Label(
                        string.Format("{0}   |   Total Fees: -${1:N0}   |   Net Refund: {2}",
                            unitValueLabel, eval.TotalCharges, netLabel),
                        boldValueStyle);
                    GUILayout.Label(
                        string.Format("• Distance/Transport: -${0:N0}   • Crew/Manpower: -${1:N0}\n• {2}: -${3:N0}   • Refurbishment: -${4:N0}",
                            eval.RecoveryTransportFee,
                            eval.ManpowerFee,
                            eval.SelectedMethod == RecoveryMethod.PoweredLanding ? "Purge & Safety" : "Cleanup & Repack",
                            eval.CleanupAndSafetyFee,
                            eval.RefurbishmentFee),
                        smallMutedStyle);
                    if (eval.ThermalDamageFee > 0)
                    {
                        GUILayout.Label(
                            string.Format("• Re-entry Heat Damage (-{0}% {1}): -${2:N0}",
                                eval.ThermalDamagePercent,
                                eval.IsThermallyShielded ? "TPS Shielded" : "No TPS Tech — Heavy Heat Scorch",
                                eval.ThermalDamageFee),
                            eval.IsThermallyShielded ? smallMutedStyle : warnStyle);
                    }
                }
                else
                {
                    GUILayout.Label("How to Make This Stage Recoverable", smallHeaderStyle);
                    if (!progression.ParachuteUnlocked && !progression.PoweredUnlocked)
                    {
                        GUILayout.Label("• Unlock 'Survivability' (+ VAB/LaunchPad upgrades) in R&D to enable recovery.", lockedStyle);
                    }
                    else
                    {
                        if (snap.ParachuteCount == 0 && progression.ParachuteUnlocked)
                            GUILayout.Label("• Quick Fix (Chutes): Add enough parachutes to slow descent below 11.5 m/s.", warnStyle);
                        else if (snap.ParachuteCount > 0 && eval.TerminalVelocityMs > StageRecoveryEngine.MaxSurvivableTerminalVelocityMs)
                            GUILayout.Label("• Chutes Too Small: Add more parachute capacity so Vt drops <= 11.5 m/s.", warnStyle);

                        if (progression.PoweredUnlocked)
                        {
                            if (!snap.HasProbeCore)
                                GUILayout.Label("• Powered Landing: Attach a Probe Core to this stage.", mutedStyle);
                            if (snap.LandingLegCount == 0)
                                GUILayout.Label("• Powered Landing: Attach Landing Legs to survive touchdown.", mutedStyle);
                            if (snap.ControllableEngineCount == 0 || eval.LandingTwr < StageRecoveryEngine.MinPoweredTwr)
                                GUILayout.Label("• Powered Landing: Stage needs a liquid engine with TWR >= 1.15.", mutedStyle);
                            if (eval.AvailableDeltaV < eval.RequiredDeltaV)
                                GUILayout.Label(string.Format("• Powered Landing: Keep ~{0:0.#}% tank fuel for the {1:N0} m/s landing burn.", eval.MinFuelReservePercent, eval.RequiredDeltaV), mutedStyle);
                        }
                    }

                    if (snap.IsOrbitalReentry && !progression.OrbitalDeorbitUnlocked)
                        GUILayout.Label("• Orbital Mode: Requires R&D Orbital De-orbit unlock + facility levels.", lockedStyle);
                }
            }
        }

        private void DrawFooter()
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("3D highlight colors: Green = Powered, Gold = Parachute, Red = Lost", smallMutedStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("UI Style...", GUILayout.Width(96f), GUILayout.Height(28f)))
                {
                    showUiStylePopup = true;
                    showRequirementsPopup = false;
                    showHistoryPopup = false;
                    showGuidePopup = false;
                }
                GUILayout.Space(6f);
                if (GUILayout.Button("Close", GUILayout.Width(110f), GUILayout.Height(28f)))
                {
                    Close();
                }
            }
        }

        private void SetFuelPercent(float pct)
        {
            simulatedFuelPercent = Mathf.Clamp(pct, 0f, 100f);
            RefreshAnalysis();
        }

        private void DrawHistoryView(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(boxStyle))
                {
                    GUILayout.Label("Stage Recovery — Career Recovery Ledger", titleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Planner", GUILayout.Width(140f), GUILayout.Height(24f)))
                        showHistoryPopup = false;
                }

                GUILayout.Space(6f);
                historyUI.Draw(455f, MainWindowWidth - 40f);
            }

            GUI.DragWindow();
        }

        // Renders the inline UI Style picker view using the shared 3-theme selector in ContractBuilderVisuals.
        private void DrawUiStyleView(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(boxStyle))
                {
                    GUILayout.Label("Mission Controller — Choose UI Style", titleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Planner", GUILayout.Width(140f), GUILayout.Height(24f)))
                        showUiStylePopup = false;
                }

                GUILayout.Space(8f);
                ContractBuilderVisuals.DrawUiThemeSelector(boxStyle, smallHeaderStyle, mutedStyle, GUI.skin.button);
            }

            GUI.DragWindow();
        }

        private void DrawGuideView(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(boxStyle))
                {
                    GUILayout.Label("Stage Recovery — How It Works (Player Guide)", titleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Planner", GUILayout.Width(140f), GUILayout.Height(24f)))
                        showGuidePopup = false;
                }

                GUILayout.Space(6f);
                guideScrollPos = GUILayout.BeginScrollView(guideScrollPos, GUILayout.Height(480f));

                DrawGuideSection(
                    "1. Using the HAB Planner & 3D Rocket Glow",
                    "• Left Column (Separation Stack): Lists each decoupled stage top-to-bottom. Radial boosters on the same decoupler are grouped together (e.g. Stage 3 x4) and Launch Clamps are ignored.\n" +
                    "• Click any stage card to highlight its parts directly on your 3D rocket: Green = SpaceX Powered, Gold = Parachutes, Red = Lost.\n" +
                    "• Fuel Reserve Sim: Defaults to 0% for empty parachute stages. Raise it to 10%–25% to preview leftover landing fuel for SpaceX powered boosters.");

                GUILayout.Space(4f);

                DrawGuideSection(
                    "2. Parachute vs. Powered (SpaceX) Landing",
                    "• Parachute Recovery: Checks stage mass vs. attached parachutes. Aim for <= 11.5 m/s touchdown speed to survive, and <= 7.5 m/s for top reliability (60%–84%).\n" +
                    "• Powered Landing (SpaceX): Requires a Probe Core, Landing Legs, a throttleable liquid engine (TWR >= 1.15), and >= 300 m/s Δv (or de-orbit Δv + 350 m/s from orbit). Higher reliability (82%–95%) and lower refurbishment fees.\n" +
                    "• If a stage qualifies for both methods, MCE automatically picks Powered Landing.");

                GUILayout.Space(4f);

                DrawGuideSection(
                    "3. Orbital Auto-Deorbit & Re-entry Heat Damage",
                    "• Suborbital / Manually De-orbited stages (Pe < atmosphere) are recovered automatically at ~23 km—no Orbital Auto switch needed.\n" +
                    "• Stable Orbit stages stay safely in orbit unless you arm 'Orbital Auto-Recover' on the stage's Probe Core. When armed and unloaded, MCE checks fuel/gear/unlocks and auto-deorbits (or aborts safely with a warning if something is missing).\n" +
                    "• Heat Damage: 0% for slow low-altitude drops (< 1,250 m/s & < 90 km Ap), 20% for hot suborbital (5% with TPS tech or Heat Shield), and 40% for full orbital re-entry (10% with TPS tech or Heat Shield).");

                GUILayout.Space(4f);

                DrawGuideSection(
                    "4. Refunds, Discounts & Career Ledger",
                    "• Refund = Dry stage value + remaining fuel value, minus transport (distance from KSC), recovery crew, cleanup, refurbishment, and any heat damage.\n" +
                    "• Upgrading your VAB gives up to a 15% discount on crew and refurbishment fees.\n" +
                    "• Click History... (or Ledger in the Space Center Custom Mission Dossier) to view per-launch net costs and total Career savings.");

                GUILayout.EndScrollView();
            }

            GUI.DragWindow();
        }

        private void DrawGuideSection(string heading, string body)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label(heading, smallHeaderStyle);
                GUILayout.Space(2f);
                GUILayout.Label(body, mutedStyle);
            }
        }

        private void DrawRequirementsView(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(boxStyle))
                {
                    GUILayout.Label("Stage Recovery — Tech & Facility Requirements", titleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Refresh Status", GUILayout.Width(118f), GUILayout.Height(24f)))
                        RefreshAnalysis();
                    GUILayout.Space(4f);
                    if (GUILayout.Button("<- Back to Planner", GUILayout.Width(140f), GUILayout.Height(24f)))
                        showRequirementsPopup = false;
                }

                GUILayout.Space(6f);
                reqScrollPos = GUILayout.BeginScrollView(reqScrollPos, GUILayout.Height(480f));

                DrawRequirementSection(
                    "Parachute Stage Recovery",
                    progression.ParachuteUnlocked,
                    progression.ParachuteRequirements,
                    "Stage must carry enough parachutes (Est. Vt <= 11.5 m/s). Higher failure risk & cleanup fees than powered landings.");

                GUILayout.Space(4f);

                DrawRequirementSection(
                    "Powered (SpaceX) Stage Landing",
                    progression.PoweredUnlocked,
                    progression.PoweredRequirements,
                    "Stage hardware required: Probe Core + Landing Legs + Liquid Engines (TWR >= 1.15) + >= 300 m/s Δv remaining.");

                GUILayout.Space(4f);

                DrawRequirementSection(
                    "Orbital 2nd-Stage Auto-Deorbit",
                    progression.OrbitalDeorbitUnlocked,
                    progression.OrbitalRequirements,
                    "Arm a stage's Probe Core ('Orbital Auto-Recover') to de-orbit automatically after payload separation in Kerbin orbit.");

                GUILayout.Space(4f);

                DrawRequirementSection(
                    "Re-entry Heat Shielding (TPS)",
                    progression.ThermalProtectionUnlocked,
                    progression.ThermalRequirements,
                    "Orbital / fast suborbital stages take re-entry scorch damage instead of burning up: 40% damage unshielded (10% shielded) for Orbital, 20% -> 5% for Hot Suborbital.");

                GUILayout.Space(4f);

                using (new GUILayout.VerticalScope(boxStyle))
                {
                    GUILayout.Label(
                        string.Format("Bonus Science Nodes ({0}/{1} Unlocked)", progression.RecoveryTechScore, progression.MaxTechScore),
                        titleStyle);
                    GUILayout.Label("Each unlocked node improves automated recovery reliability.", mutedStyle);
                    GUILayout.Space(3f);

                    for (int i = 0; i < progression.BonusTechItems.Count; i++)
                    {
                        DrawRequirementRow(progression.BonusTechItems[i]);
                    }
                }

                GUILayout.EndScrollView();

                GUILayout.Space(6f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("VAB / LaunchPad / Tracking Station upgrades + R&D nodes raise recovery caps & payouts.", smallMutedStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Planner", GUILayout.Width(145f), GUILayout.Height(28f)))
                        showRequirementsPopup = false;
                    GUILayout.Space(4f);
                    if (GUILayout.Button("Close", GUILayout.Width(95f), GUILayout.Height(28f)))
                        Close();
                }
            }

            GUI.DragWindow();
        }

        private void DrawRequirementSection(string header, bool unlocked, List<RequirementItem> items, string note)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(header, titleStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(unlocked ? "UNLOCKED" : "LOCKED", unlocked ? okStyle : lockedStyle);
                }

                GUILayout.Label(note, mutedStyle);
                GUILayout.Space(4f);

                for (int i = 0; i < items.Count; i++)
                {
                    DrawRequirementRow(items[i]);
                }
            }
        }

        private void DrawRequirementRow(RequirementItem item)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(item.IsMet ? "[OK]" : "[NEED]", item.IsMet ? okStyle : lockedStyle, GUILayout.Width(54f));
                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Label(item.Label, item.IsMet ? okStyle : boldValueStyle);
                    if (!string.IsNullOrEmpty(item.Detail))
                        GUILayout.Label(item.Detail, mutedStyle);
                }
            }
        }
    }
}
