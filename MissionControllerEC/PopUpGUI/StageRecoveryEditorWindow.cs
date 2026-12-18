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
        private const float MainWindowWidth = 900f;
        private const float MainWindowHeight = 680f;
        private const float StackColumnWidth = 308f;
        private const float OutcomeArtSize = 76f;
        private const int MainWindowId = 48291737;

        private static float EffectiveWidth => Math.Min(MainWindowWidth, Math.Max(760f, Screen.width - 40f));
        private static float EffectiveHeight => Math.Min(MainWindowHeight, Math.Max(560f, Screen.height - 40f));

        private static StageRecoveryEditorWindow instance;
        private static Texture2D parachuteArtTex;
        private static Texture2D poweredArtTex;
        private static Texture2D lostArtTex;
        private static bool outcomeArtLoaded;
        private static Rect mainRect = new Rect(30f, 65f, MainWindowWidth, MainWindowHeight);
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
        private string pendingTooltip = string.Empty;

        private bool stylesInitialized;
        private MceUiTheme lastStyleTheme;
        private readonly List<Texture2D> ownedStyleTextures = new List<Texture2D>();
        private GUIStyle windowStyle;
        private GUIStyle windowTitleBarStyle;
        private GUIStyle headerBoxStyle;
        private GUIStyle boxStyle;
        private GUIStyle selectedBoxStyle;
        private GUIStyle subtleCardStyle;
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
        private GUIStyle buttonStyle;
        private GUIStyle activeBtnStyle;
        private GUIStyle closeXBtnStyle;
        private GUIStyle pillOkStyle;
        private GUIStyle pillWarnStyle;
        private GUIStyle pillLockedStyle;

        private Texture2D refreshIcon;
        private Texture2D historyIcon;
        private Texture2D techIcon;
        private Texture2D guideIcon;
        private Texture2D okIcon;
        private Texture2D failIcon;
        private Texture2D warnIcon;

        private GUIStyle BtnStyle => buttonStyle ?? GUI.skin.button;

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

        private float windowOpenedAt;
        private float animatedRecoveryFrac;

        private void Awake()
        {
            windowOpenedAt = Time.unscaledTime;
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
            DisposeStyleResources();
            MceUiThemeKit.Dispose();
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
            // Rebuild GUIStyles and procedural icons whenever the active MceUiTheme changes.
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme)
                return;

            DisposeStyleResources();

            stylesInitialized = true;
            lastStyleTheme = theme;
            bool isAi = theme != MceUiTheme.VanillaKspUi;
            GUI.skin = HighLogic.Skin;

            Texture2D frameTex = MceUiThemeKit.MakeWindowFrameTex(ownedStyleTextures, 48);
            Texture2D headerTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.12f, 0.14f, 0.17f, 0.98f), new Color(0.24f, 0.28f, 0.34f, 1f));
            Texture2D boxTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.16f, 0.18f, 0.22f, 0.97f), new Color(0.26f, 0.30f, 0.37f, 1f));
            Texture2D subtleTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.14f, 0.16f, 0.20f, 0.96f), new Color(0.24f, 0.28f, 0.35f, 1f));
            Texture2D selectedTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.15f, 0.23f, 0.31f, 0.98f), new Color(0.32f, 0.58f, 0.80f, 1f));

            Texture2D btnNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.24f, 0.28f, 0.34f, 1f), new Color(0.35f, 0.40f, 0.48f, 1f), new Color(0.40f, 0.45f, 0.54f, 1f));
            Texture2D btnHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.31f, 0.36f, 0.44f, 1f), new Color(0.46f, 0.54f, 0.66f, 1f), new Color(0.52f, 0.60f, 0.72f, 1f));
            Texture2D btnActiveTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.16f, 0.36f, 0.52f, 1f), new Color(0.34f, 0.68f, 0.94f, 1f), new Color(0.42f, 0.76f, 0.98f, 1f));
            Texture2D closeNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.52f, 0.16f, 0.16f, 1f), new Color(0.68f, 0.25f, 0.25f, 1f));
            Texture2D closeHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.68f, 0.22f, 0.22f, 1f), new Color(0.86f, 0.35f, 0.35f, 1f));

            Texture2D pillOkTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.14f, 0.42f, 0.24f, 0.96f), new Color(0.32f, 0.74f, 0.45f, 1f));
            Texture2D pillWarnTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.48f, 0.32f, 0.10f, 0.96f), new Color(0.84f, 0.58f, 0.20f, 1f));
            Texture2D pillLockedTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.46f, 0.16f, 0.16f, 0.96f), new Color(0.78f, 0.30f, 0.30f, 1f));

            windowStyle = MceUiThemeKit.CreateWindowStyle(isAi, frameTex);
            windowTitleBarStyle = MceUiThemeKit.CreateTitleBarStyle();
            headerBoxStyle = MceUiThemeKit.CreateBoxStyle(isAi, headerTex, new RectOffset(9, 9, 6, 6));
            boxStyle = MceUiThemeKit.CreateBoxStyle(isAi, boxTex, new RectOffset(9, 9, 7, 7));
            subtleCardStyle = MceUiThemeKit.CreateBoxStyle(isAi, subtleTex, new RectOffset(8, 8, 6, 6));
            selectedBoxStyle = MceUiThemeKit.CreateBoxStyle(isAi, selectedTex, new RectOffset(9, 9, 7, 7));
            if (!isAi)
                selectedBoxStyle.normal.background = HighLogic.Skin.button.onNormal.background;

            buttonStyle = MceUiThemeKit.CreateButtonStyle(isAi, btnNormalTex, btnHoverTex, btnActiveTex, Color.white, new RectOffset(8, 8, 3, 3), 11);
            buttonStyle.imagePosition = ImagePosition.ImageLeft;
            buttonStyle.wordWrap = false;

            activeBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, btnActiveTex, btnActiveTex, btnActiveTex, new Color(0.55f, 0.95f, 0.68f), new RectOffset(8, 8, 3, 3), 11);
            activeBtnStyle.fontStyle = FontStyle.Bold;
            activeBtnStyle.imagePosition = ImagePosition.ImageLeft;
            activeBtnStyle.wordWrap = false;
            if (!isAi)
            {
                activeBtnStyle.normal.textColor = new Color(0.45f, 0.95f, 0.60f);
                activeBtnStyle.hover.textColor = new Color(0.45f, 0.95f, 0.60f);
            }

            closeXBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, closeNormalTex, closeHoverTex, closeHoverTex, Color.white, new RectOffset(4, 4, 2, 2), 12);
            closeXBtnStyle.fontStyle = FontStyle.Bold;

            pillOkStyle = MceUiThemeKit.CreatePillStyle(pillOkTex, new Color(0.86f, 1f, 0.90f));
            pillWarnStyle = MceUiThemeKit.CreatePillStyle(pillWarnTex, new Color(1f, 0.92f, 0.75f));
            pillLockedStyle = MceUiThemeKit.CreatePillStyle(pillLockedTex, new Color(1f, 0.86f, 0.86f));

            dividerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.62f, 0.76f, 0.94f) }
            };

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.78f, 0.34f) }
            };

            smallHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.92f, 0.96f, 1f) }
            };

            mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.82f, 0.87f, 0.93f) }
            };

            smallMutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.73f, 0.79f, 0.87f) }
            };

            okStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.42f, 0.95f, 0.55f) }
            };

            warnStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.80f, 0.28f) }
            };

            lockedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.45f, 0.36f) }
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
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            BuildProceduralIcons(theme);
            EnsureOutcomeTexturesLoaded();
        }

        private void DisposeStyleResources()
        {
            MceUiThemeKit.DisposeAll(ownedStyleTextures);
            refreshIcon = null;
            historyIcon = null;
            techIcon = null;
            guideIcon = null;
            okIcon = null;
            failIcon = null;
            warnIcon = null;
            stylesInitialized = false;
        }

        private void BuildProceduralIcons(MceUiTheme theme)
        {
            MceUiThemeKit.Palette pal = new MceUiThemeKit.Palette(theme);
            refreshIcon = BuildRefreshIcon16(pal);
            historyIcon = BuildLedgerIcon16(pal);
            techIcon = BuildTechIcon16(pal);
            guideIcon = BuildGuideIcon16(pal);
            okIcon = BuildOkIcon16(pal);
            failIcon = BuildFailIcon16(pal);
            warnIcon = BuildWarnIcon16(pal);
        }

        private Texture2D BuildRefreshIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawArc(p, s, 7.5f, 7.5f, 4.8f, 35f, 315f, pal.Primary);
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(13f, 10f), new Vector2(9f, 11f), new Vector2(11f, 14f), pal.Primary);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildLedgerIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 3, 2, 10, 12, pal.Secondary);
            MceUiThemeKit.DrawRect(p, s, 5, 10, 6, 2, pal.Accent);
            MceUiThemeKit.DrawRect(p, s, 5, 7, 6, 1, pal.Success);
            MceUiThemeKit.DrawRect(p, s, 5, 4, 5, 1, pal.Primary);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildTechIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawCircleRing(p, s, 7.5f, 7.5f, 5.2f, 0.8f, pal.Primary);
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 2.2f, pal.Accent);
            MceUiThemeKit.DrawDisc(p, s, 12.2f, 10.5f, 1.4f, pal.Success);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildGuideIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.0f, pal.Primary);
            MceUiThemeKit.DrawRect(p, s, 7, 4, 2, 5, pal.White);
            MceUiThemeKit.DrawRect(p, s, 7, 11, 2, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildOkIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.0f, pal.Success);
            MceUiThemeKit.DrawLine(p, s, 4, 7, 7, 4, pal.White, 2);
            MceUiThemeKit.DrawLine(p, s, 7, 4, 12, 11, pal.White, 2);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildFailIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.0f, pal.Danger);
            MceUiThemeKit.DrawLine(p, s, 5, 5, 10, 10, pal.White, 2);
            MceUiThemeKit.DrawLine(p, s, 5, 10, 10, 5, pal.White, 2);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildWarnIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(7.5f, 13.5f), new Vector2(1.5f, 2.5f), new Vector2(13.5f, 2.5f), pal.Warning);
            MceUiThemeKit.DrawRect(p, s, 7, 6, 2, 4, pal.White);
            MceUiThemeKit.DrawRect(p, s, 7, 3, 2, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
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

        private void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            InitStyles();
            MceUiThemeKit.BeginTooltipPass(ref pendingTooltip);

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

            bool isAi = ContractBuilderVisuals.CurrentUiTheme != MceUiTheme.VanillaKspUi;
            float w = EffectiveWidth;
            float h = EffectiveHeight;
            mainRect.width = w;
            mainRect.height = h;
            mainRect.x = Mathf.Clamp(mainRect.x, 10f, Math.Max(10f, Screen.width - w - 10f));
            mainRect.y = Mathf.Clamp(mainRect.y, 10f, Math.Max(10f, Screen.height - h - 10f));

            mainRect = ClickThruBlocker.GUILayoutWindow(
                MainWindowId,
                mainRect,
                windowFn,
                isAi ? string.Empty : GetActiveWindowTitle(),
                windowStyle,
                GUILayout.Width(w),
                GUILayout.Height(h));
            MceUiThemeKit.DrawFloatingTooltip(pendingTooltip, MainWindowId);
        }

        private string GetActiveWindowTitle()
        {
            if (showRequirementsPopup) return "Mission Controller \u2014 Stage Recovery Tech & Rules";
            if (showHistoryPopup) return "Mission Controller \u2014 Stage Recovery History";
            if (showGuidePopup) return "Mission Controller \u2014 Stage Recovery Guide";
            if (showUiStylePopup) return "Mission Controller \u2014 UI Style";
            return "Mission Controller \u2014 HAB Stage Recovery Planner";
        }

        private void DrawMainWindow(int id)
        {
            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
                {
                    DrawTopBanner();
                    GUILayout.Space(5f);

                    using (new GUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
                    {
                        DrawSeparationStackColumn();
                        GUILayout.Space(6f);
                        DrawStageInspectorColumn();
                    }

                    GUILayout.Space(5f);
                    DrawFooter();
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(mainRect, GetActiveWindowTitle(), windowTitleBarStyle, closeXBtnStyle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawTopBanner()
        {
            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            bool recoveryEnabled = settings == null || settings.StageRecoveryEnabled;

            double totalRecoverable = stageAssessments.Sum(a => a.SelectedMethod != RecoveryMethod.None ? a.GroupNetRecovery : 0.0);
            double netLaunchCost = Math.Max(0.0, shipTotalCost - totalRecoverable);
            double recoveryPct = shipTotalCost > 1.0 ? (totalRecoverable / shipTotalCost) * 100.0 : 0.0;

            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(string.Format("Launch Cost: ${0:N0}", shipTotalCost), boldValueStyle, GUILayout.Width(175f));
                    GUILayout.Label(
                        string.Format("Est. Recovered: +${0:N0} ({1:0.#}%)", totalRecoverable, recoveryPct),
                        totalRecoverable > 0 ? okStyle : smallMutedStyle,
                        GUILayout.Width(250f));
                    GUILayout.Label(string.Format("Net Cost: ${0:N0}", netLaunchCost), infoStyle);
                    GUILayout.FlexibleSpace();
                    GUIContent refreshContent = refreshIcon != null ? new GUIContent(" Refresh", refreshIcon) : new GUIContent("Refresh");
                    if (GUILayout.Button(refreshContent, BtnStyle, GUILayout.Width(86f), GUILayout.Height(24f)))
                        RefreshAnalysis();
                }

                float targetFrac = (float)Math.Max(0.0, Math.Min(1.0, recoveryPct / 100.0));
                if (Event.current.type == EventType.Repaint)
                    animatedRecoveryFrac = Mathf.MoveTowards(animatedRecoveryFrac, targetFrac, Time.unscaledDeltaTime * 2.5f);

                GUILayout.Space(3f);
                Rect barRect = GUILayoutUtility.GetRect(0f, 5f, GUILayout.ExpandWidth(true));
                Color fillCol = recoveryPct >= 50.0
                    ? new Color(0.28f, 0.88f, 0.56f, 1f)
                    : (recoveryPct > 0.5 ? new Color(0.98f, 0.76f, 0.25f, 1f) : new Color(0.55f, 0.58f, 0.65f, 0.7f));
                MceUiThemeKit.DrawAnimatedBar(barRect, animatedRecoveryFrac, fillCol, new Color(0.08f, 0.10f, 0.14f, 0.85f));

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    DrawMiniTechPill("Chutes", progression.ParachuteUnlocked, isBasicWarn: false);
                    GUILayout.Space(4f);
                    DrawMiniTechPill("Powered", progression.PoweredUnlocked, isBasicWarn: false);
                    GUILayout.Space(4f);
                    DrawMiniTechPill("Orbital", progression.OrbitalDeorbitUnlocked, isBasicWarn: false);
                    GUILayout.Space(4f);
                    DrawMiniTechPill("TPS", progression.ThermalProtectionUnlocked, isBasicWarn: true);
                    GUILayout.Space(8f);
                    GUILayout.Label(
                        string.Format("VAB Lv{0} \u2022 Pad Lv{1} \u2022 Radar Lv{2} \u2022 Tech {3}/{4}",
                            progression.VabLevel, progression.PadLevel, progression.TrackingLevel,
                            progression.RecoveryTechScore, progression.MaxTechScore),
                        smallMutedStyle);
                    GUILayout.FlexibleSpace();

                    GUIContent histContent = historyIcon != null ? new GUIContent(" History...", historyIcon) : new GUIContent("History...");
                    if (GUILayout.Button(histContent, BtnStyle, GUILayout.Width(96f), GUILayout.Height(24f)))
                    {
                        showHistoryPopup = true;
                        showRequirementsPopup = false;
                        showGuidePopup = false;
                    }
                    GUILayout.Space(4f);
                    GUIContent techContent = techIcon != null ? new GUIContent(" Tech & Rules...", techIcon) : new GUIContent("Tech & Rules...");
                    if (GUILayout.Button(techContent, BtnStyle, GUILayout.Width(122f), GUILayout.Height(24f)))
                    {
                        showRequirementsPopup = true;
                        showHistoryPopup = false;
                        showGuidePopup = false;
                        RefreshAnalysis();
                    }
                    GUILayout.Space(4f);
                    GUIContent guideContent = guideIcon != null ? new GUIContent(" Guide...", guideIcon) : new GUIContent("Guide...");
                    if (GUILayout.Button(guideContent, BtnStyle, GUILayout.Width(84f), GUILayout.Height(24f)))
                    {
                        showGuidePopup = true;
                        showHistoryPopup = false;
                        showRequirementsPopup = false;
                        guideScrollPos = Vector2.zero;
                    }
                }

                if (!recoveryEnabled)
                {
                    GUILayout.Space(3f);
                    using (new GUILayout.HorizontalScope())
                    {
                        MceUiThemeKit.DrawInlineIcon(warnIcon, 16f);
                        GUILayout.Space(4f);
                        GUILayout.Label("Warning: Stage Recovery is currently disabled in MCE Difficulty Settings.", warnStyle);
                    }
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(string.Format("Fuel Reserve Sim: {0:0}%", simulatedFuelPercent), boldValueStyle, GUILayout.Width(150f));
                    float newFuel = GUILayout.HorizontalSlider(simulatedFuelPercent, 0f, 100f, GUILayout.Width(155f));
                    if (Math.Abs(newFuel - simulatedFuelPercent) >= 0.5f)
                        SetFuelPercent(Mathf.Round(newFuel));

                    GUILayout.Space(4f);
                    DrawFuelPresetBtn("0%", 0f);
                    DrawFuelPresetBtn("10%", 10f);
                    DrawFuelPresetBtn("15%", 15f);
                    DrawFuelPresetBtn("25%", 25f);
                    DrawFuelPresetBtn("50%", 50f);

                    GUILayout.Space(10f);
                    bool newOrbital = GUILayout.Toggle(simulateOrbitalMode, " Orbital Re-entry");
                    if (newOrbital != simulateOrbitalMode)
                    {
                        simulateOrbitalMode = newOrbital;
                        RefreshAnalysis();
                    }
                }
            }
            MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));
        }

        private void DrawMiniTechPill(string label, bool unlocked, bool isBasicWarn)
        {
            string text = unlocked ? label + ": OK" : (isBasicWarn ? label + ": BASIC" : label + ": LOCK");
            GUIStyle style = unlocked ? pillOkStyle : (isBasicWarn ? pillWarnStyle : pillLockedStyle);
            GUILayout.Label(text, style, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
        }

        private void DrawFuelPresetBtn(string label, float pct)
        {
            bool active = Math.Abs(simulatedFuelPercent - pct) < 0.5f;
            if (GUILayout.Button(label, active ? activeBtnStyle : BtnStyle, GUILayout.Width(40f), GUILayout.Height(22f)))
                SetFuelPercent(pct);
            GUILayout.Space(2f);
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

                stackScrollPos = GUILayout.BeginScrollView(stackScrollPos, GUILayout.ExpandHeight(true));

                // Top payload indicator
                using (new GUILayout.VerticalScope(subtleCardStyle))
                {
                    GUILayout.Label("PAYLOAD / UPPER CRAFT", smallHeaderStyle);
                    double droppedGross = stageAssessments.Sum(a => a.Snapshot.GroupGrossValue);
                    double payloadCost = Math.Max(0.0, shipTotalCost - droppedGross);
                    GUILayout.Label(string.Format("Retained upper vessel: ${0:N0}", payloadCost), smallMutedStyle);
                }

                if (stageAssessments.Count == 0)
                {
                    GUILayout.Space(6f);
                    using (new GUILayout.VerticalScope(subtleCardStyle))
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

                        using (new GUILayout.VerticalScope(isSelected ? selectedBoxStyle : subtleCardStyle))
                        {
                            using (new GUILayout.HorizontalScope())
                            {
                                string badge;
                                GUIStyle badgePill;
                                if (eval.SelectedMethod == RecoveryMethod.PoweredLanding)
                                {
                                    badge = string.Format("POWERED {0:0}%", eval.ActiveReliabilityPct);
                                    badgePill = pillOkStyle;
                                }
                                else if (eval.SelectedMethod == RecoveryMethod.Parachute)
                                {
                                    badge = string.Format("CHUTES {0:0}%", eval.ActiveReliabilityPct);
                                    badgePill = pillWarnStyle;
                                }
                                else
                                {
                                    badge = "LOST";
                                    badgePill = pillLockedStyle;
                                }

                                string stageTitle = snap.UnitCount > 1
                                    ? string.Format("{0} (x{1})", snap.StageLabel, snap.UnitCount)
                                    : snap.StageLabel;
                                GUILayout.Label(isSelected ? "\u25b8 " + stageTitle : stageTitle, smallHeaderStyle);
                                GUILayout.FlexibleSpace();
                                GUILayout.Label(badge, badgePill, GUILayout.ExpandWidth(false), GUILayout.Height(18f));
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

                            GUILayout.Space(2f);
                            if (GUILayout.Button(isSelected ? "Inspecting This Stage" : "Select & Highlight Stage", isSelected ? activeBtnStyle : BtnStyle, GUILayout.Height(22f)))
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
                        if (GUILayout.Button(armLabel, snap.AutoDeorbitArmed ? activeBtnStyle : BtnStyle, GUILayout.Width(148f), GUILayout.Height(24f)))
                        {
                            bool nextArmed = !snap.AutoDeorbitArmed;
                            for (int i = 0; i < snap.EditorTagModules.Count; i++)
                                snap.EditorTagModules[i].autoDeorbitRecover = nextArmed;
                            RefreshAnalysis();
                        }
                    }
                }

                GUILayout.Space(4f);
                inspectorScrollPos = GUILayout.BeginScrollView(inspectorScrollPos, GUILayout.ExpandHeight(true));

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

        private static void DrawOutcomeArtwork(Texture2D tex, bool highlight, bool swayChute = false, bool pulseThruster = false)
        {
            if (tex == null)
                return;

            Rect artRect = GUILayoutUtility.GetRect(OutcomeArtSize, OutcomeArtSize, GUILayout.Width(OutcomeArtSize), GUILayout.Height(OutcomeArtSize));
            if (Event.current.type != EventType.Repaint)
                return;

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            if (swayChute)
            {
                float angle = Mathf.Sin(Time.unscaledTime * 2.2f) * 4.5f;
                Vector2 pivot = new Vector2(artRect.x + artRect.width * 0.5f, artRect.y + artRect.height * 0.18f);
                GUIUtility.RotateAroundPivot(angle, pivot);
            }

            if (pulseThruster)
            {
                float flicker = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 14f) * Mathf.Cos(Time.unscaledTime * 5.3f);
                Vector2 nozzlePos = new Vector2(artRect.x + artRect.width * 0.5f, artRect.y + artRect.height * 0.80f);
                MceUiThemeKit.DrawGlowDot(nozzlePos, 22f, new Color(1f, 0.58f, 0.18f, 0.55f * flicker));
                MceUiThemeKit.DrawGlowDot(nozzlePos, 11f, new Color(1f, 0.90f, 0.55f, 0.80f * flicker));
            }

            GUI.color = highlight ? Color.white : new Color(0.60f, 0.64f, 0.72f, 0.85f);
            GUI.DrawTexture(artRect, tex, ScaleMode.ScaleToFit);
            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private void DrawParachuteTile(StageSnapshot snap, StageRecoveryAssessment eval)
        {
            using (new GUILayout.VerticalScope(subtleCardStyle))
            {
                bool techOk = progression.ParachuteUnlocked;
                bool hasChutes = snap.ParachuteCount > 0;
                bool speedOk = hasChutes && eval.TerminalVelocityMs <= StageRecoveryEngine.MaxSurvivableTerminalVelocityMs;

                using (new GUILayout.HorizontalScope())
                {
                    if (parachuteArtTex != null)
                    {
                        DrawOutcomeArtwork(parachuteArtTex, eval.CanAttemptParachute, swayChute: eval.CanAttemptParachute);
                        GUILayout.Space(8f);
                    }

                    using (new GUILayout.VerticalScope())
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Label("Option A: Parachute Recovery", smallHeaderStyle);
                            GUILayout.FlexibleSpace();
                            string status = !techOk ? "TECH LOCKED" : (eval.CanAttemptParachute ? "READY" : (hasChutes ? "TOO FAST" : "NO CHUTES"));
                            GUIStyle st = !techOk || !eval.CanAttemptParachute ? (eval.SelectedMethod == RecoveryMethod.PoweredLanding ? pillWarnStyle : pillLockedStyle) : pillOkStyle;
                            GUILayout.Label(status, st, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
                        }

                        GUILayout.Label(
                            string.Format("\u2022 Parachutes Attached: {0}   |   Est. Touchdown Speed: {1} (max {2:0.0} m/s, ideal <= {3:0.0} m/s)",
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
            using (new GUILayout.VerticalScope(subtleCardStyle))
            {
                bool techOk = progression.PoweredUnlocked;
                bool engineOk = snap.ControllableEngineCount > 0;
                bool twrOk = eval.LandingTwr >= StageRecoveryEngine.MinPoweredTwr;
                bool dvOk = eval.AvailableDeltaV >= eval.RequiredDeltaV;

                using (new GUILayout.HorizontalScope())
                {
                    if (poweredArtTex != null)
                    {
                        DrawOutcomeArtwork(poweredArtTex, eval.CanAttemptPowered, pulseThruster: eval.CanAttemptPowered);
                        GUILayout.Space(8f);
                    }

                    using (new GUILayout.VerticalScope())
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Label("Option B: Powered Landing (SpaceX)", smallHeaderStyle);
                            GUILayout.FlexibleSpace();
                            string status = !techOk ? "TECH LOCKED" : (eval.CanAttemptPowered ? "READY" : "MISSING ITEMS");
                            GUIStyle st = eval.CanAttemptPowered ? pillOkStyle : (techOk ? pillWarnStyle : pillLockedStyle);
                            GUILayout.Label(status, st, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
                        }

                        DrawCheckLine(snap.HasProbeCore, "Probe Core / Autonomous Control", snap.HasProbeCore ? "Probe core detected" : "Add a Probe Core (crewless command)");
                        DrawCheckLine(snap.LandingLegCount > 0, string.Format("Landing Legs ({0})", snap.LandingLegCount), snap.LandingLegCount > 0 ? "Touchdown gear present" : "Attach at least 1 Landing Leg");
                        DrawCheckLine(engineOk && twrOk, string.Format("Throttleable Engine & TWR ({0:0.00})", eval.LandingTwr),
                            !engineOk ? "Needs a throttleable liquid engine" : (twrOk ? "Above 1.15 TWR minimum" : "Increase engine thrust or lighten stage"));
                        DrawCheckLine(dvOk, string.Format("Landing Fuel \u0394v ({0:N0} / {1:N0} m/s)", eval.AvailableDeltaV, eval.RequiredDeltaV),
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
                MceUiThemeKit.DrawInlineIcon(ok ? okIcon : failIcon, 16f);
                GUILayout.Space(5f);
                GUILayout.Label(title + " \u2014 " + detail, ok ? smallMutedStyle : mutedStyle);
            }
        }

        private void DrawFixChecklistAndCosts(StageSnapshot snap, StageRecoveryAssessment eval)
        {
            using (new GUILayout.VerticalScope(subtleCardStyle))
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
                if (GUILayout.Button("UI Style...", BtnStyle, GUILayout.Width(92f), GUILayout.Height(24f)))
                {
                    showUiStylePopup = true;
                    showRequirementsPopup = false;
                    showHistoryPopup = false;
                    showGuidePopup = false;
                }
                GUILayout.Space(6f);
                if (GUILayout.Button("Close", BtnStyle, GUILayout.Width(84f), GUILayout.Height(24f)))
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
            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
                {
                    using (new GUILayout.HorizontalScope(headerBoxStyle))
                    {
                        MceUiThemeKit.DrawInlineIcon(historyIcon, 18f);
                        GUILayout.Space(6f);
                        GUILayout.Label("Stage Recovery \u2014 Career Finance & Recovery Ledger", titleStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("<- Back to Planner", BtnStyle, GUILayout.Width(145f), GUILayout.Height(24f)))
                            showHistoryPopup = false;
                    }
                    MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));

                    GUILayout.Space(6f);
                    historyUI.Draw(0f, Math.Max(420f, mainRect.width - 36f), () => { showHistoryPopup = false; });
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(mainRect, GetActiveWindowTitle(), windowTitleBarStyle, closeXBtnStyle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        // Renders the inline UI Style picker view using the shared 2-theme selector in ContractBuilderVisuals.
        private void DrawUiStyleView(int id)
        {
            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
                {
                    using (new GUILayout.HorizontalScope(headerBoxStyle))
                    {
                        GUILayout.Label("Mission Controller \u2014 Choose UI Style", titleStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("<- Back to Planner", BtnStyle, GUILayout.Width(145f), GUILayout.Height(24f)))
                            showUiStylePopup = false;
                    }
                    MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));

                    GUILayout.Space(8f);
                    ContractBuilderVisuals.DrawUiThemeSelector(boxStyle, smallHeaderStyle, mutedStyle, activeBtnStyle);
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(mainRect, GetActiveWindowTitle(), windowTitleBarStyle, closeXBtnStyle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawGuideView(int id)
        {
            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
                {
                    using (new GUILayout.HorizontalScope(headerBoxStyle))
                    {
                        MceUiThemeKit.DrawInlineIcon(guideIcon, 18f);
                        GUILayout.Space(6f);
                        GUILayout.Label("Stage Recovery \u2014 How It Works (Player Guide)", titleStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("<- Back to Planner", BtnStyle, GUILayout.Width(145f), GUILayout.Height(24f)))
                            showGuidePopup = false;
                    }
                    MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));

                    GUILayout.Space(6f);
                    guideScrollPos = GUILayout.BeginScrollView(guideScrollPos, GUILayout.ExpandHeight(true));

                    DrawGuideSection(
                        "1. Using the HAB Planner & 3D Rocket Glow",
                        "\u2022 Left Column (Separation Stack): Lists each decoupled stage top-to-bottom. Radial boosters on the same decoupler are grouped together (e.g. Stage 3 x4) and Launch Clamps are ignored.\n" +
                        "\u2022 Click any stage card to highlight its parts directly on your 3D rocket: Green = SpaceX Powered, Gold = Parachutes, Red = Lost.\n" +
                        "\u2022 Fuel Reserve Sim: Defaults to 0% for empty parachute stages. Raise it to 10%\u201325% to preview leftover landing fuel for SpaceX powered boosters.");

                    GUILayout.Space(4f);

                    DrawGuideSection(
                        "2. Parachute vs. Powered (SpaceX) Landing",
                        "\u2022 Parachute Recovery: Checks stage mass vs. attached parachutes. Aim for <= 11.5 m/s touchdown speed to survive, and <= 7.5 m/s for top reliability (60%\u201384%).\n" +
                        "\u2022 Powered Landing (SpaceX): Requires a Probe Core, Landing Legs, a throttleable liquid engine (TWR >= 1.15), and >= 300 m/s \u0394v (or de-orbit \u0394v + 350 m/s from orbit). Higher reliability (82%\u201395%) and lower refurbishment fees.\n" +
                        "\u2022 If a stage qualifies for both methods, MCE automatically picks Powered Landing.");

                    GUILayout.Space(4f);

                    DrawGuideSection(
                        "3. Orbital Auto-Deorbit & Re-entry Heat Damage",
                        "\u2022 Suborbital / Manually De-orbited stages (Pe < atmosphere) are recovered automatically at ~23 km \u2014 no Orbital Auto switch needed.\n" +
                        "\u2022 Stable Orbit stages stay safely in orbit unless you arm 'Orbital Auto-Recover' on the stage's Probe Core. When armed and unloaded, MCE checks fuel/gear/unlocks and auto-deorbits (or aborts safely with a warning if something is missing).\n" +
                        "\u2022 Heat Damage: 0% for slow low-altitude drops (< 1,250 m/s & < 90 km Ap), 20% for hot suborbital (5% with TPS tech or Heat Shield), and 40% for full orbital re-entry (10% with TPS tech or Heat Shield).");

                    GUILayout.Space(4f);

                    DrawGuideSection(
                        "4. Refunds, Discounts & Career Ledger",
                        "\u2022 Refund = Dry stage value + remaining fuel value, minus transport (distance from KSC), recovery crew, cleanup, refurbishment, and any heat damage.\n" +
                        "\u2022 Upgrading your VAB gives up to a 15% discount on crew and refurbishment fees.\n" +
                        "\u2022 Click History... (or Ledger in the Space Center Custom Mission Dossier) to view per-launch net costs and total Career savings.");

                    GUILayout.EndScrollView();

                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Tip: Hover any stage card in the planner to check exact hardware readiness.", smallMutedStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("<- Back to Planner", BtnStyle, GUILayout.Width(145f), GUILayout.Height(24f)))
                            showGuidePopup = false;
                    }
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(mainRect, GetActiveWindowTitle(), windowTitleBarStyle, closeXBtnStyle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawGuideSection(string heading, string body)
        {
            using (new GUILayout.VerticalScope(subtleCardStyle))
            {
                GUILayout.Label(heading, smallHeaderStyle);
                GUILayout.Space(2f);
                GUILayout.Label(body, mutedStyle);
            }
        }

        private void DrawRequirementsView(int id)
        {
            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
                {
                    using (new GUILayout.HorizontalScope(headerBoxStyle))
                    {
                        MceUiThemeKit.DrawInlineIcon(techIcon, 18f);
                        GUILayout.Space(6f);
                        GUILayout.Label("Stage Recovery \u2014 Tech & Facility Requirements", titleStyle);
                        GUILayout.FlexibleSpace();
                        GUIContent refreshContent = refreshIcon != null ? new GUIContent(" Refresh Status", refreshIcon) : new GUIContent("Refresh Status");
                        if (GUILayout.Button(refreshContent, BtnStyle, GUILayout.Width(124f), GUILayout.Height(24f)))
                            RefreshAnalysis();
                        GUILayout.Space(4f);
                        if (GUILayout.Button("<- Back to Planner", BtnStyle, GUILayout.Width(145f), GUILayout.Height(24f)))
                            showRequirementsPopup = false;
                    }
                    MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));

                    GUILayout.Space(6f);
                    reqScrollPos = GUILayout.BeginScrollView(reqScrollPos, GUILayout.ExpandHeight(true));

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
                        "Stage hardware required: Probe Core + Landing Legs + Liquid Engines (TWR >= 1.15) + >= 300 m/s \u0394v remaining.");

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

                    using (new GUILayout.VerticalScope(subtleCardStyle))
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            MceUiThemeKit.DrawInlineIcon(techIcon, 16f);
                            GUILayout.Space(6f);
                            GUILayout.Label(
                                string.Format("Bonus Science Nodes ({0}/{1} Unlocked)", progression.RecoveryTechScore, progression.MaxTechScore),
                                titleStyle);
                        }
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
                        if (GUILayout.Button("<- Back to Planner", BtnStyle, GUILayout.Width(145f), GUILayout.Height(24f)))
                            showRequirementsPopup = false;
                        GUILayout.Space(4f);
                        if (GUILayout.Button("Close", BtnStyle, GUILayout.Width(84f), GUILayout.Height(24f)))
                            Close();
                    }
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(mainRect, GetActiveWindowTitle(), windowTitleBarStyle, closeXBtnStyle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawRequirementSection(string header, bool unlocked, List<RequirementItem> items, string note)
        {
            using (new GUILayout.VerticalScope(subtleCardStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    MceUiThemeKit.DrawInlineIcon(unlocked ? okIcon : failIcon, 16f);
                    GUILayout.Space(6f);
                    GUILayout.Label(header, titleStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(unlocked ? "UNLOCKED" : "LOCKED", unlocked ? pillOkStyle : pillLockedStyle, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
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
                MceUiThemeKit.DrawInlineIcon(item.IsMet ? okIcon : failIcon, 16f);
                GUILayout.Space(6f);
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
