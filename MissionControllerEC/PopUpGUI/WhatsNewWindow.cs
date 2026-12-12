using System;
using System.IO;
using System.Reflection;
using ClickThroughFix;
using UnityEngine;

namespace MissionControllerEC.PopUpGUI
{
    /// <summary>
    /// Space Center "What's New" popup for Mission Controller 3.
    /// Automatically displays once per release version (persisting lastSeenVersion
    /// in GameData/Missioncontroller/PluginData/whatsnew.cfg) and can be reopened
    /// anytime from the Space Center masthead or the MC3_DEV QA console.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
    public class WhatsNewWindow : MonoBehaviour
    {
        internal const string CurrentVersion = "3.4.5";

        private static WhatsNewWindow instance;
        private static readonly int WindowId = 849302;

        private Rect windowRect = new Rect(0f, 0f, 640f, 540f);
        private Vector2 scrollPos;
        private bool isVisible;
        private bool dynamicallySpawned;
        private bool centeredOnce;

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
        private GUIStyle sectionStyle;
        private GUIStyle bodyStyle;

        // =========================================================================
        // Public Open / Close Entry Points
        // =========================================================================

        /// <summary>
        /// Opens the What's New window on demand (from the Space Center masthead
        /// or the MC3_DEV preview button), spawning a temporary host if needed.
        /// </summary>
        internal static void Open()
        {
            if (instance != null)
            {
                instance.isVisible = true;
                instance.centeredOnce = false;
                return;
            }

            GameObject host = new GameObject("MC3_WhatsNewWindow");
            WhatsNewWindow win = host.AddComponent<WhatsNewWindow>();
            win.dynamicallySpawned = true;
            win.isVisible = true;
        }

        /// <summary>
        /// Closes the What's New window without modifying saved seen-version state.
        /// </summary>
        internal static void Close()
        {
            if (instance == null) return;
            instance.isVisible = false;
            if (instance.dynamicallySpawned)
            {
                WhatsNewWindow closing = instance;
                instance = null;
                Destroy(closing.gameObject);
            }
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

        private void Start()
        {
            // Only auto-popup on Space Center entry if this version has not been acknowledged yet.
            if (!dynamicallySpawned && HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                string lastSeen = ReadLastSeenVersion();
                if (!string.Equals(lastSeen, CurrentVersion, StringComparison.OrdinalIgnoreCase))
                {
                    isVisible = true;
                }
            }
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
            if (!isVisible) return;

            // Guard against null camera or IVA overlay states where KSP UI is inactive.
            if (Camera.main == null) return;

            // Bug fix — Lesson learned: Unity resets GUI.skin every OnGUI pass, so assign the
            // active theme skin each frame instead of only inside InitStyles().
            GUI.skin = HighLogic.Skin;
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
                "Mission Controller 3 — What's New in v" + CurrentVersion,
                windowStyle,
                GUILayout.Width(640f),
                GUILayout.Height(540f));
        }

        private void DrawWindow(int id)
        {
            // Masthead with MCE emblem and version summary
            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D emblem = ContractBuilderVisuals.GetMceEmblem();
                    if (emblem != null)
                    {
                        Rect slot = GUILayoutUtility.GetRect(36f, 36f, GUILayout.Width(36f), GUILayout.Height(36f));
                        GUI.DrawTexture(slot, emblem, ScaleMode.ScaleToFit);
                        GUILayout.Space(8f);
                    }

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label("WHAT'S NEW IN MISSION CONTROLLER 3 — v" + CurrentVersion, titleStyle);
                        GUILayout.Label("Modern 2-Theme UI, Flight Contracts Reader, Resource API & Finance Ledger", subtitleStyle);
                    }
                }
            }

            GUILayout.Space(6f);

            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));

            DrawHighlightSection(
                "New in v3.4.5: 2-Theme Modern UI Overhaul",
                "• Overhauled all Mission Controller windows with a unified dark-slate Modern UI theme (alongside the classic KSP Vanilla theme), crisp procedural icons, subtle animations, and a full-width Custom & Modular Mission Builder.");

            DrawHighlightSection(
                "New in v3.4.5: Flight Command Active Contracts Reader",
                "• Clicking the MCE toolbar button in Flight now opens a read-only Active Contracts Reader with agency logos, live deadline countdowns, collapsible objective trees, and quick access to the Finance Ledger and Paid Revert quotes.");

            DrawHighlightSection(
                "New in v3.4.5: Resource Hotspot Targeting & MC3Api v3.4.5",
                "• Mark mining hotspots directly on M700-scanned planets in Map View & Tracking Station using a unified stock and modded resource catalog, backed by the new MC3Api v3.4.5 SDK for add-on mods, Stage Recovery hooks, and pre-launch recovery estimates.");

            DrawHighlightSection(
                "New in v3.4.5: Finance Ledger Mission Payouts & External Save Storage",
                "• Added a dedicated Mission Payouts tab to the Finance Ledger tracking advances, milestones, and completions, persisted per-save in an external MC3_FinanceLedger.cfg file that stays safe across quickloads and reverts.");

            DrawHighlightSection(
                "New in RC4: Stock EVA Repair Kits & Native Repair Panel",
                "• Satellite & Station Repair contracts now use stock KSP EVA Repair Kits—pack at least 1 kit in your Engineer's inventory before heading out on EVA.\n" +
                "• Replaced the old Repair Panel popup with a native in-game diagnostics window matching all 3 MC3 UI themes, and hardened Klaw-grab and docking tracking (including Relay satellites).");

            DrawHighlightSection(
                "New in RC4: Paid Revert Interception & Custom Tech Tree Support",
                "• Clicking Revert Flight from KSP's pause menu or post-crash summary now routes straight into MC3's Paid Simulation Revert window in Career and Science modes.\n" +
                "• Added automatic capability fallback for modded/overhaul tech trees, planet/moon names on all contract titles, and all-body Map-View target occlusion.");

            DrawHighlightSection(
                "New Constellation Phasing Contracts & Map Guides",
                "• Added a brand-new Constellation Phasing contract type (available both as random contracts in Mission Control and in the Custom / Modular Mission Builder) to space out multi-satellite networks evenly (180°, 120°, or 90° apart).\n" +
                "• Map View now displays a glowing target slot, tolerance wedge, and orbital clock hands to help you line up each satellite's spacing and orbital period.");

            DrawHighlightSection(
                "New Kessler Orbital Debris Cleanup Contracts",
                "• Added procedural Debris Cleanup contracts that spot your real spent stages and space junk orbiting Kerbin, Mun, or Minmus.\n" +
                "• Grab the debris with a Klaw (or attach parts on EVA) and either de-orbit it to burn up/impact, or bring it home safely with parachutes to cash in on Stage Recovery salvage value.");

            DrawHighlightSection(
                "Upgraded Orbital & Surface Research Scan Missions",
                "• Orbital Ionization Scan contracts now highlight a glowing target scan zone along your orbit across any planet or moon—enter the green zone to run your scan, and progress automatically pauses and resumes across multiple orbital passes.\n" +
                "• Surface Ground Scan contracts now place a target landing circle and 3D terrain beacon on the surface so you know the exact spot to touch down.");

            DrawHighlightSection(
                "Universal Target Markers & Flight HUD Pointers",
                "• Contract targets (repairs, crew transfers, supply runs, docking targets, and debris) now show glowing markers in Map View plus 3D diamonds and off-screen directional edge arrows in Flight and EVA—pointing right to the Repair Panel on repair jobs.\n" +
                "• Added an optional Difficulty Setting to show a clean cyan 3D HUD pointer for any vessel or docking port you target in KSP.");

            DrawHighlightSection(
                "Built-In Stock Alarm Clock Support & ComSat Improvements",
                "• Automatically creates Stock KSP 1.12 Alarm Clock reminders (including 1-day contract deadline warnings) when Kerbal Alarm Clock isn't installed, and removes the old green on-screen countdown text.\n" +
                "• Expanded custom ComSat orbital hold timers from 2 up to 15 Kerbin days.");

            GUILayout.EndScrollView();

            GUILayout.Space(8f);

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("You can reopen this summary anytime via \"What's New\" in the Space Center MCE header.", subtitleStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Got It", GUILayout.Width(120f), GUILayout.Height(30f)))
                {
                    SaveLastSeenVersion(CurrentVersion);
                    Close();
                }
            }

            GUI.DragWindow();
        }

        private void DrawHighlightSection(string heading, string body)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                GUILayout.Label(heading, sectionStyle);
                GUILayout.Space(2f);
                GUILayout.Label(body, bodyStyle);
            }
            GUILayout.Space(4f);
        }

        private void InitStyles()
        {
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme) return;

            stylesInitialized = true;
            lastStyleTheme = theme;
            GUI.skin = HighLogic.Skin;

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
                fontSize = 14,
                normal = { textColor = Color.white }
            };

            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.65f, 0.85f, 1f) }
            };

            sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                normal = { textColor = new Color(0.45f, 0.90f, 0.65f) }
            };

            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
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

        // =========================================================================
        // PluginData Persistence (whatsnew.cfg)
        // =========================================================================

        private static string GetConfigPath()
        {
            string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (!string.IsNullOrEmpty(dllDir))
                return Path.GetFullPath(Path.Combine(dllDir, "..", "PluginData", "whatsnew.cfg"));

            return Path.Combine(KSPUtil.ApplicationRootPath ?? string.Empty, "GameData", "Missioncontroller", "PluginData", "whatsnew.cfg");
        }

        private static string ReadLastSeenVersion()
        {
            try
            {
                string path = GetConfigPath();
                if (!File.Exists(path)) return string.Empty;

                ConfigNode root = ConfigNode.Load(path);
                if (root == null) return string.Empty;

                ConfigNode node = root.GetNode("MC3_WHATS_NEW");
                if (node != null)
                    return node.GetValue("lastSeenVersion") ?? string.Empty;

                return root.GetValue("lastSeenVersion") ?? string.Empty;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MCE3 WhatsNew] Failed to read whatsnew.cfg: " + ex.Message);
                return string.Empty;
            }
        }

        private static void SaveLastSeenVersion(string version)
        {
            try
            {
                string path = GetConfigPath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                ConfigNode root = new ConfigNode();
                ConfigNode node = root.AddNode("MC3_WHATS_NEW");
                node.AddValue("lastSeenVersion", version);
                root.Save(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MCE3 WhatsNew] Failed to save whatsnew.cfg: " + ex.Message);
            }
        }
    }
}
