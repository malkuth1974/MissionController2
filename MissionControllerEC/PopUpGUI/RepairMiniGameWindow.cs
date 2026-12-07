using ClickThroughFix;
using UnityEngine;

namespace MissionControllerEC.PopUpGUI
{
    /// <summary>
    /// Native IMGUI replacement for the legacy mceuipanels.dat AssetBundle repair window.
    /// Drives the 3-slider EVA Repair mini-game directly on the active RepairPanel part module
    /// using MC3's 3-theme styling and ClickThroughBlocker.
    /// </summary>
    internal class RepairMiniGameWindow : MonoBehaviour
    {
        private static RepairMiniGameWindow instance;
        private static readonly int WindowId = 849305;

        private RepairPanel activePanel;
        private bool openedForLivePanel;
        private Rect windowRect = new Rect(0f, 0f, 380f, 340f);
        private bool centeredOnce;
        private string statusMessage = "Press Test Systems to begin.";

        private bool stylesInitialized;
        private MceUiTheme lastStyleTheme;
        private Texture2D windowBgTex;
        private Texture2D boxBgTex;
        private Texture2D headerBgTex;
        private GUIStyle windowStyle;
        private GUIStyle headerBoxStyle;
        private GUIStyle boxStyle;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle statusStyle;
        private GUIStyle labelStyle;

        internal static bool IsOpen => instance != null;

        // =========================================================================
        // Public Open / Close / Status Entry Points
        // =========================================================================

        /// <summary>
        /// Opens (or retargets) the native Repair Mini-Game window for the given RepairPanel.
        /// </summary>
        internal static void Open(RepairPanel panel)
        {
            if (instance != null)
            {
                if (instance.activePanel != panel)
                    instance.statusMessage = "Press Test Systems to begin.";
                instance.activePanel = panel;
                instance.openedForLivePanel = (panel != null);
                return;
            }

            GameObject host = new GameObject("MC3_RepairMiniGameWindow");
            RepairMiniGameWindow win = host.AddComponent<RepairMiniGameWindow>();
            win.activePanel = panel;
            win.openedForLivePanel = (panel != null);
        }

        /// <summary>
        /// Closes the Repair Mini-Game window if currently open.
        /// </summary>
        internal static void Close()
        {
            if (instance == null) return;
            RepairMiniGameWindow closing = instance;
            instance = null;
            Destroy(closing.gameObject);
        }

        /// <summary>
        /// Updates the diagnostic status line shown inside the Repair window.
        /// </summary>
        internal static void UpdateStatus(string message)
        {
            if (instance != null && !string.IsNullOrEmpty(message))
                instance.statusMessage = message;
        }

        // =========================================================================
        // Unity / KSP Lifecycle
        // =========================================================================

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            if (instance == this) instance = null;

            if (windowBgTex != null) Destroy(windowBgTex);
            if (boxBgTex != null) Destroy(boxBgTex);
            if (headerBgTex != null) Destroy(headerBgTex);
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            Close();
        }

        // =========================================================================
        // IMGUI Rendering & Theme Styling
        // =========================================================================

        private void OnGUI()
        {
            if (Camera.main == null) return;

            // Bug fix — Lesson learned: If the target RepairPanel vessel/part is destroyed or unloaded
            // while open, close cleanly instead of silently falling back to Preview Mode.
            if (openedForLivePanel && activePanel == null)
            {
                Close();
                return;
            }

            // Bug fix — Lesson learned: Unity resets GUI.skin every OnGUI pass, so assign the
            // active theme skin each frame instead of only inside InitStyles().
            GUI.skin = ContractBuilderVisuals.CurrentUiTheme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;
            InitStyles();

            if (!centeredOnce)
            {
                windowRect.x = Mathf.Max(20f, (Screen.width - windowRect.width) * 0.5f);
                windowRect.y = Mathf.Max(20f, (Screen.height - windowRect.height) * 0.5f);
                centeredOnce = true;
            }

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                "Mission Controller 3 — EVA Repair Panel",
                windowStyle,
                GUILayout.Width(380f));
        }

        private void DrawWindow(int id)
        {
            string vesselLabel = activePanel != null && activePanel.part != null && activePanel.part.vessel != null
                ? activePanel.part.vessel.vesselName
                : "Repair Panel Preview";

            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                GUILayout.Label("REPAIR PANEL DIAGNOSTICS", titleStyle);
                GUILayout.Label("Target: " + vesselLabel, subtitleStyle);
            }

            GUILayout.Space(6f);

            // Live diagnostic prompt & EVA Repair Kit inventory status
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label("Status: " + statusMessage, statusStyle);
                if (activePanel != null)
                {
                    int kitCount = activePanel.GetEvaRepairKitCount();
                    string kitLine = kitCount >= 1
                        ? "EVA Repair Kits: " + kitCount + " (1 used on completion)"
                        : "EVA Repair Kits: 0 — Pack an EVA Repair Kit!";
                    GUILayout.Label(kitLine, subtitleStyle);
                }
                else
                {
                    GUILayout.Label("EVA Repair Kits: 1 (Preview)", subtitleStyle);
                }
            }

            GUILayout.Space(6f);

            // Step 1: Engineer system check
            if (GUILayout.Button("1. Test Systems (Engineer Check)", GUILayout.Height(28f)))
            {
                if (activePanel != null)
                    activePanel.CheckSystems();
                else
                    statusMessage = "Preview Mode — Purge Battery Coolant";
            }

            GUILayout.Space(6f);

            // Step 2: 3-Slider Mini-Game
            using (new GUILayout.VerticalScope(boxStyle))
            {
                if (activePanel != null)
                {
                    activePanel.PartUICoolSlider = DrawSystemSlider("Battery Coolant", activePanel.PartUICoolSlider);
                    GUILayout.Space(4f);
                    activePanel.PartUICoolSlider2 = DrawSystemSlider("Air Pressure Purge", activePanel.PartUICoolSlider2);
                    GUILayout.Space(4f);
                    activePanel.PartUICoolSlider3 = DrawSystemSlider("HMI Reset", activePanel.PartUICoolSlider3);
                }
                else
                {
                    DrawSystemSlider("Battery Coolant", 0f);
                    GUILayout.Space(4f);
                    DrawSystemSlider("Air Pressure Purge", 0f);
                    GUILayout.Space(4f);
                    DrawSystemSlider("HMI Reset", 0f);
                }
            }

            GUILayout.Space(8f);

            // Step 3: Complete Repair & Close
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("2. Complete Repair", GUILayout.Height(30f)))
                {
                    if (activePanel != null)
                        activePanel.EnableRepair();
                    else
                        statusMessage = "Preview Mode — Repair Complete!";
                }

                GUILayout.Space(8f);

                if (GUILayout.Button("Close", GUILayout.Width(90f), GUILayout.Height(30f)))
                {
                    if (activePanel != null)
                        activePanel.closeDoor();
                    else
                        Close();
                }
            }

            GUI.DragWindow();
        }

        private float DrawSystemSlider(string label, float currentValue)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(label, labelStyle, GUILayout.Width(140f));
                float updated = GUILayout.HorizontalSlider(currentValue, 0f, 1f);
                GUILayout.Label(Mathf.RoundToInt(updated * 100f) + "%", labelStyle, GUILayout.Width(42f));
                return updated;
            }
        }

        private void InitStyles()
        {
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme) return;

            stylesInitialized = true;
            lastStyleTheme = theme;
            GUI.skin = theme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            windowBgTex = MakeTex(windowBgTex, new Color(0.10f, 0.12f, 0.16f, 0.97f));
            boxBgTex = MakeTex(boxBgTex, new Color(0.06f, 0.08f, 0.11f, 0.92f));
            headerBgTex = MakeTex(headerBgTex, new Color(0.08f, 0.13f, 0.19f, 0.96f));

            windowStyle = new GUIStyle(GUI.skin.window);
            if (theme == MceUiTheme.AiCodedUi)
            {
                windowStyle.normal.background = windowBgTex;
                windowStyle.onNormal.background = windowBgTex;
                windowStyle.focused.background = windowBgTex;
                windowStyle.onFocused.background = windowBgTex;
            }

            headerBoxStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
                headerBoxStyle.normal.background = headerBgTex;
            headerBoxStyle.padding = new RectOffset(10, 10, 8, 8);

            boxStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
                boxStyle.normal.background = boxBgTex;
            boxStyle.padding = new RectOffset(10, 10, 8, 8);

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                normal = { textColor = Color.white }
            };

            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.65f, 0.85f, 1f) }
            };

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.45f, 0.90f, 0.65f) }
            };

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12
            };
        }

        private static Texture2D MakeTex(Texture2D existing, Color color)
        {
            if (existing == null)
                existing = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            Color[] pixels = { color, color, color, color };
            existing.SetPixels(pixels);
            existing.Apply();
            return existing;
        }
    }
}
