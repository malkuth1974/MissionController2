using System;
using System.Collections.Generic;
using ClickThroughFix;
using KSP.UI.Screens;
using ToolbarControl_NS;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// HAB (VAB/SPH) Stage Recovery Planner window + Requirements/Tech Checklist popup.
    /// </summary>
    internal class StageRecoveryEditorWindow : MonoBehaviour
    {
        private const float MainWindowWidth = 610f;
        private const float ReqWindowWidth = 500f;
        private const int MainWindowId = 48291737;
        private const int ReqWindowId = 48291738;

        private static StageRecoveryEditorWindow instance;
        private static Texture2D windowBgTex;
        private static Texture2D boxBgTex;
        private static Rect mainRect = new Rect(40f, 80f, MainWindowWidth, 620f);
        private static Rect reqRect = new Rect(665f, 80f, ReqWindowWidth, 550f);
        private static float simulatedFuelPercent = 15f;
        private static bool simulateOrbitalMode = false;

        private ToolbarControl toolbarButton;
        private bool showRequirementsPopup;
        private StageRecoveryProgression progression;
        private List<StageRecoveryAssessment> stageAssessments = new List<StageRecoveryAssessment>();
        private Vector2 stageScrollPos;
        private Vector2 reqScrollPos;

        private bool stylesInitialized;
        private GUIStyle windowStyle;
        private GUIStyle boxStyle;
        private GUIStyle wrapToggleStyle;
        private GUIStyle titleStyle;
        private GUIStyle mutedStyle;
        private GUIStyle okStyle;
        private GUIStyle warnStyle;
        private GUIStyle lockedStyle;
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
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            GameEvents.onEditorShipModified.Remove(OnEditorShipModified);
            GameEvents.onEditorRestart.Remove(OnEditorRestart);
            GameEvents.onEditorLoad.Remove(OnEditorLoad);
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
            RefreshAnalysis();
        }

        private void OnEditorLoad(ShipConstruct ship, CraftBrowserDialog.LoadType loadType)
        {
            RefreshAnalysis();
        }

        private void RefreshAnalysis()
        {
            progression = StageRecoveryEngine.GetProgressionStatus();
            ShipConstruct ship = EditorLogic.fetch != null ? EditorLogic.fetch.ship : null;
            stageAssessments = StageRecoveryEngine.AnalyzeEditorShip(ship, simulatedFuelPercent / 100.0, simulateOrbitalMode);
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

            wrapToggleStyle = new GUIStyle(GUI.skin.toggle)
            {
                fontSize = 12,
                wordWrap = true
            };

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13
            };

            mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.84f, 0.88f, 0.93f) }
            };

            okStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.45f, 0.95f, 0.55f) }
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

            boldValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
        }

        private void OnGUI()
        {
            InitStyles();
            GUI.skin = HighLogic.Skin;

            if (progression == null)
                RefreshAnalysis();

            mainRect = ClickThruBlocker.GUILayoutWindow(
                MainWindowId,
                mainRect,
                DrawMainWindow,
                "Mission Controller — HAB Stage Recovery Planner",
                windowStyle,
                GUILayout.Width(MainWindowWidth));

            if (showRequirementsPopup)
            {
                reqRect = ClickThruBlocker.GUILayoutWindow(
                    ReqWindowId,
                    reqRect,
                    DrawRequirementsWindow,
                    "Stage Recovery — Tech & Facility Requirements",
                    windowStyle,
                    GUILayout.Width(ReqWindowWidth));
            }
        }

        private void DrawMainWindow(int id)
        {
            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            bool recoveryEnabled = settings == null || settings.StageRecoveryEnabled;

            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    GUILayout.Label(
                        string.Format("VAB: Lv {0}/{1}   |   LaunchPad: Lv {2}/{3}   |   Radar Center: Lv {4}/{5}   |   Bonus Tech: {6}/{7}",
                            progression.VabLevel, progression.VabMaxLevel,
                            progression.PadLevel, progression.PadMaxLevel,
                            progression.TrackingLevel, progression.TrackingMaxLevel,
                            progression.RecoveryTechScore, progression.MaxTechScore),
                        boldValueStyle);

                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label(
                            "Parachutes: " + (progression.ParachuteUnlocked ? "UNLOCKED" : "LOCKED"),
                            progression.ParachuteUnlocked ? okStyle : lockedStyle,
                            GUILayout.Width(175f));
                        GUILayout.Label(
                            "Powered (SpaceX): " + (progression.PoweredUnlocked ? "UNLOCKED" : "LOCKED"),
                            progression.PoweredUnlocked ? okStyle : lockedStyle,
                            GUILayout.Width(210f));
                        GUILayout.Label(
                            "Orbital De-orbit: " + (progression.OrbitalDeorbitUnlocked ? "UNLOCKED" : "LOCKED"),
                            progression.OrbitalDeorbitUnlocked ? okStyle : lockedStyle);
                    }

                    if (!recoveryEnabled)
                    {
                        GUILayout.Label("Note: Stage Recovery is currently disabled in MCE Difficulty Settings.", warnStyle);
                    }

                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(showRequirementsPopup ? "Hide Requirements Checklist" : "View Tech & Upgrade Requirements...", GUILayout.Height(26f)))
                        {
                            showRequirementsPopup = !showRequirementsPopup;
                            if (showRequirementsPopup)
                                RefreshAnalysis();
                        }
                        if (GUILayout.Button("Refresh Ship", GUILayout.Width(110f), GUILayout.Height(26f)))
                        {
                            RefreshAnalysis();
                        }
                    }
                }

                GUILayout.Space(4f);

                using (new GUILayout.VerticalScope(boxStyle))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label(string.Format("Simulated Fuel Remaining at Separation: {0:0}%", simulatedFuelPercent), boldValueStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("10%", GUILayout.Width(42f))) SetFuelPercent(10f);
                        if (GUILayout.Button("15%", GUILayout.Width(42f))) SetFuelPercent(15f);
                        if (GUILayout.Button("25%", GUILayout.Width(42f))) SetFuelPercent(25f);
                        if (GUILayout.Button("50%", GUILayout.Width(42f))) SetFuelPercent(50f);
                    }

                    float newFuel = GUILayout.HorizontalSlider(simulatedFuelPercent, 5f, 100f);
                    if (Math.Abs(newFuel - simulatedFuelPercent) >= 0.5f)
                    {
                        SetFuelPercent(Mathf.Round(newFuel));
                    }
                    GUILayout.Space(4f);
                    using (new GUILayout.HorizontalScope())
                    {
                        bool newOrbital = GUILayout.Toggle(simulateOrbitalMode, GUIContent.none, GUILayout.Width(22f));
                        if (newOrbital != simulateOrbitalMode)
                        {
                            simulateOrbitalMode = newOrbital;
                            RefreshAnalysis();
                        }
                        GUILayout.Label("Simulate LKO Orbital De-orbit & Reentry", boldValueStyle);
                        GUILayout.FlexibleSpace();
                    }
                    GUILayout.Label(
                        "Adds ~60 m/s de-orbit + 350 m/s orbital landing Δv & reentry TPS inspection.",
                        mutedStyle);
                }

                GUILayout.Space(4f);

                stageScrollPos = GUILayout.BeginScrollView(stageScrollPos, GUILayout.Height(315f));
                if (stageAssessments.Count == 0)
                {
                    using (new GUILayout.VerticalScope(boxStyle))
                    {
                        GUILayout.Label(
                            "No separable booster/first stages detected yet.\nAdd a decoupler below your upper stage to preview booster recovery.",
                            mutedStyle);
                    }
                }
                else
                {
                    for (int i = 0; i < stageAssessments.Count; i++)
                    {
                        DrawStageCard(stageAssessments[i]);
                    }
                }
                GUILayout.EndScrollView();

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Close", GUILayout.Width(110f), GUILayout.Height(28f)))
                    {
                        Close();
                    }
                }
            }

            GUI.DragWindow();
        }

        private void SetFuelPercent(float pct)
        {
            simulatedFuelPercent = Mathf.Clamp(pct, 5f, 100f);
            RefreshAnalysis();
        }

        private void DrawStageCard(StageRecoveryAssessment eval)
        {
            StageSnapshot snap = eval.Snapshot;

            GUIStyle methodStyle = eval.SelectedMethod == RecoveryMethod.PoweredLanding
                ? okStyle
                : eval.SelectedMethod == RecoveryMethod.Parachute
                    ? warnStyle
                    : lockedStyle;

            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(
                        string.Format("{0}  ({1} parts  |  Dry {2:0.00} t  |  Land {3:0.00} t  |  Value ${4:N0})",
                            snap.StageLabel, snap.PartCount, snap.DryMassTons, snap.TotalMassTons, snap.GrossValue),
                        titleStyle);

                    if (snap.EditorTagModules.Count > 0)
                    {
                        GUILayout.FlexibleSpace();
                        string armLabel = snap.AutoDeorbitArmed ? "Orbital Auto: ARMED" : "Orbital Auto: Off";
                        if (GUILayout.Button(armLabel, snap.AutoDeorbitArmed ? okStyle : GUI.skin.button, GUILayout.Width(150f)))
                        {
                            bool nextArmed = !snap.AutoDeorbitArmed;
                            for (int i = 0; i < snap.EditorTagModules.Count; i++)
                                snap.EditorTagModules[i].autoDeorbitRecover = nextArmed;
                            RefreshAnalysis();
                        }
                    }
                }

                GUILayout.Label("Method: " + eval.MethodLabel, methodStyle);

                GUILayout.Label(
                    string.Format("Parachutes: {0} (Est. Vt: {1})   |   Powered: Probe={2}, Legs={3}, TWR={4:0.00}, Δv={5:N0}/{6:N0} m/s",
                        snap.ParachuteCount,
                        snap.ParachuteCount > 0 ? string.Format("{0:0.0} m/s", eval.TerminalVelocityMs) : "N/A",
                        snap.HasProbeCore ? "Yes" : "No",
                        snap.LandingLegCount,
                        eval.LandingTwr,
                        eval.AvailableDeltaV,
                        eval.RequiredDeltaV),
                    mutedStyle);

                if (eval.SelectedMethod == RecoveryMethod.Parachute && !snap.IsOrbitalReentry)
                {
                    GUILayout.Label("Parachute landing: No fuel required (burn 100% of tank).", mutedStyle);
                }
                else if (eval.SelectedMethod == RecoveryMethod.Parachute && snap.IsOrbitalReentry)
                {
                    GUILayout.Label(
                        string.Format("Minimum full-tank fuel for {0:N0} m/s orbital de-orbit burn: ~{1:0.#}%", snap.DeorbitDeltaV, eval.MinFuelReservePercent),
                        mutedStyle);
                }
                else if (snap.ControllableEngineCount > 0 && eval.MinFuelReservePercent > 0)
                {
                    GUILayout.Label(
                        string.Format("Minimum full-tank fuel to keep for {0:N0} m/s SpaceX burn: ~{1:0.#}%", eval.RequiredDeltaV, eval.MinFuelReservePercent),
                        mutedStyle);
                }

                if (eval.SelectedMethod != RecoveryMethod.None)
                {
                    GUILayout.Label(
                        string.Format("Success Chance: {0:0.#}%   |   Total Charges: -${1:N0}   |   Est. Net Payout: +${2:N0}",
                            eval.ActiveReliabilityPct, eval.TotalCharges, eval.EstimatedNetRecovery),
                        boldValueStyle);
                    GUILayout.Label(
                        string.Format("Recovery/Transport: -${0:N0}  |  Manpower: -${1:N0}  |  {2}: -${3:N0}  |  Refurb: -${4:N0}",
                            eval.RecoveryTransportFee,
                            eval.ManpowerFee,
                            eval.SelectedMethod == RecoveryMethod.PoweredLanding ? "Purge/Safety" : "Cleanup/Repack",
                            eval.CleanupAndSafetyFee,
                            eval.RefurbishmentFee),
                        mutedStyle);
                }
                else
                {
                    GUILayout.Label("Why: " + eval.StatusReason, lockedStyle);
                }
            }
        }

        private void DrawRequirementsWindow(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                reqScrollPos = GUILayout.BeginScrollView(reqScrollPos, GUILayout.Height(460f));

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

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Refresh Status", GUILayout.Height(26f)))
                        RefreshAnalysis();
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Close", GUILayout.Width(100f), GUILayout.Height(26f)))
                        showRequirementsPopup = false;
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
