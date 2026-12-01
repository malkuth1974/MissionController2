using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using ClickThroughFix;
using Contracts;
using MissionControllerEC.MCEParameters;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Modern ClickThroughBlocker-backed Satellite / Probe Core configuration and transmission window.
    /// Styled to match ContractBuilderWindow and StageRecoveryEditorWindow.
    /// </summary>
    internal class SatelliteCoreWindow : MonoBehaviour
    {
        private const float WindowWidth = 380f;
        private const int WindowId = 48291737;
        private const string PositionFileRelativePath = "../PluginData/MceGUILocation2.dat";
        private const string PositionNodeName = "SatelliteUI";

        private struct ContractTargetEntry
        {
            public string ContractTitle;
            public string SatType;
            public float Frequency;
        }

        private static SatelliteCoreWindow instance;
        private static Rect windowRect = new Rect(
            (Screen.width - WindowWidth) * 0.5f,
            Mathf.Max(60f, (Screen.height - 360f) * 0.35f),
            WindowWidth,
            100f);
        private static bool positionLoaded;

        private MCESatelliteCore targetCore;
        private Vector2 targetsScrollPos;
        private bool stylesInitialized;
        private Texture2D windowBgTex;
        private Texture2D boxBgTex;
        private GUIStyle windowStyle;
        private GUIStyle boxStyle;
        private GUIStyle sectionStyle;
        private GUIStyle mutedStyle;
        private GUIStyle boldValueStyle;
        private GUIStyle freqValueStyle;
        private GUIStyle okStyle;
        private GUIStyle warnStyle;
        private GUIStyle lockedStyle;

        internal static bool IsOpen => instance != null && instance.targetCore != null;
        internal static MCESatelliteCore CurrentTarget => instance != null ? instance.targetCore : null;

        internal static void Open(MCESatelliteCore core)
        {
            if (core == null)
                return;

            if (core.dataLocked)
            {
                core.openSatUI = false;
                ScreenMessages.PostScreenMessage("You Are Locked Out Of This System. Mission Control Locked.", 10f);
                return;
            }

            LoadSavedPositionIfNeeded();

            if (instance != null)
            {
                if (instance.targetCore != null && instance.targetCore != core)
                    instance.targetCore.openSatUI = false;

                instance.targetCore = core;
                core.openSatUI = true;
                return;
            }

            GameObject host = new GameObject("MCE_SatelliteCoreWindow");
            instance = host.AddComponent<SatelliteCoreWindow>();
            instance.targetCore = core;
            core.openSatUI = true;
        }

        internal static void Close()
        {
            if (instance == null)
                return;

            SatelliteCoreWindow closing = instance;
            instance = null;

            if (closing.targetCore != null)
            {
                closing.targetCore.openSatUI = false;
                closing.targetCore = null;
            }

            SaveWindowPosition();
            Destroy(closing.gameObject);
        }

        private void Awake()
        {
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);

            if (targetCore != null)
            {
                targetCore.openSatUI = false;
                targetCore = null;
            }

            if (windowBgTex != null)
            {
                Destroy(windowBgTex);
                windowBgTex = null;
            }
            if (boxBgTex != null)
            {
                Destroy(boxBgTex);
                boxBgTex = null;
            }

            if (instance == this)
                instance = null;
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            Close();
        }

        private void Update()
        {
            if (targetCore == null)
            {
                Close();
                return;
            }

            if (HighLogic.LoadedSceneIsFlight &&
                FlightGlobals.ActiveVessel != null &&
                targetCore.vessel != null &&
                targetCore.vessel != FlightGlobals.ActiveVessel)
            {
                Close();
                return;
            }

            if (targetCore.dataLocked)
                Close();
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

            sectionStyle = new GUIStyle(GUI.skin.label)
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

            boldValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            freqValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.45f, 0.95f, 0.55f) }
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
        }

        private void OnGUI()
        {
            if (targetCore == null)
                return;

            InitStyles();
            GUI.skin = HighLogic.Skin;

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                "Mission Controller — Satellite Core Control",
                windowStyle,
                GUILayout.Width(WindowWidth));
        }

        private void DrawWindow(int id)
        {
            if (targetCore == null)
            {
                GUI.DragWindow();
                return;
            }

            bool controlsLocked = targetCore.AreControlsLocked;

            using (new GUILayout.VerticalScope())
            {
                // Status card
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    string partTitle = targetCore.part != null && targetCore.part.partInfo != null
                        ? targetCore.part.partInfo.title
                        : "Satellite Core";
                    GUILayout.Label(partTitle, sectionStyle);

                    if (targetCore.dataLocked)
                    {
                        GUILayout.Label("Status: DATA LOCKED (Packet already transmitted)", lockedStyle);
                    }
                    else if (controlsLocked)
                    {
                        GUILayout.Label("Status: In Flight — Satellite Type locked (Frequency active)", warnStyle);
                    }
                    else
                    {
                        GUILayout.Label("Status: Editor / Prelaunch — All controls unlocked", okStyle);
                    }
                }

                GUILayout.Space(6f);

                // Active contract targets helper card
                List<ContractTargetEntry> activeTargets = CollectActiveContractTargets();
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    GUILayout.Label("Active Satellite Contract Targets", sectionStyle);
                    GUILayout.Space(2f);

                    if (activeTargets.Count == 0)
                    {
                        GUILayout.Label("No active satellite data contracts.", mutedStyle);
                    }
                    else
                    {
                        bool useScroll = activeTargets.Count > 2;
                        if (useScroll)
                            targetsScrollPos = GUILayout.BeginScrollView(targetsScrollPos, GUILayout.Height(110f));

                        foreach (ContractTargetEntry target in activeTargets)
                        {
                            bool typeMatch = string.Equals(targetCore.satTypeDisplay, target.SatType, StringComparison.OrdinalIgnoreCase);
                            bool freqMatch = Math.Abs(targetCore.frequencyModulation - target.Frequency) < 0.05f;
                            bool allMatch = typeMatch && freqMatch;

                            using (new GUILayout.HorizontalScope())
                            {
                                string label = string.Format(
                                    CultureInfo.InvariantCulture,
                                    "{0} | Freq {1:0.0}  ({2})",
                                    target.SatType,
                                    target.Frequency,
                                    target.ContractTitle);
                                GUILayout.Label(label, allMatch ? okStyle : mutedStyle);
                                GUILayout.FlexibleSpace();
                                GUILayout.Label(allMatch ? "READY" : "MATCH?", allMatch ? okStyle : warnStyle, GUILayout.Width(54f));
                                if (GUILayout.Button("Match", GUILayout.Width(56f), GUILayout.Height(20f)))
                                {
                                    targetCore.ApplyContractTarget(target.SatType, target.Frequency);
                                }
                            }
                        }

                        if (useScroll)
                            GUILayout.EndScrollView();
                    }
                }

                GUILayout.Space(6f);

                // Frequency & Ground Link card
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Frequency Settings", sectionStyle);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(targetCore.frequencyModulation.ToString("0.0", CultureInfo.InvariantCulture), freqValueStyle);
                    }

                    GUILayout.Space(4f);

                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("-1", GUILayout.Height(24f))) targetCore.AdjustFrequency(-1.0f);
                        if (GUILayout.Button("-0.5", GUILayout.Height(24f))) targetCore.AdjustFrequency(-0.5f);
                        if (GUILayout.Button("+0.5", GUILayout.Height(24f))) targetCore.AdjustFrequency(0.5f);
                        if (GUILayout.Button("+1", GUILayout.Height(24f))) targetCore.AdjustFrequency(1.0f);
                    }

                    GUILayout.Space(6f);

                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Ground Station Lock:", mutedStyle, GUILayout.Width(145f));
                        string lockText = string.IsNullOrEmpty(MCESatelliteCore.GroundStationLockedText)
                            ? "Not Needed"
                            : MCESatelliteCore.GroundStationLockedText;

                        GUIStyle lockStyle = lockText == "Locked"
                            ? okStyle
                            : (lockText == "No Lock" || lockText == "NoLock")
                                ? lockedStyle
                                : mutedStyle;

                        GUILayout.Label(lockText, lockStyle);
                    }
                }

                GUILayout.Space(6f);

                // Payload configuration card
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    GUILayout.Label("Payload Configuration", sectionStyle);
                    GUILayout.Space(4f);

                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Satellite Type:", mutedStyle, GUILayout.Width(105f));
                        if (GUILayout.Button("<", GUILayout.Width(28f), GUILayout.Height(22f)))
                            targetCore.StepSatelliteType(-1);
                        GUILayout.Label(targetCore.satTypeDisplay, boldValueStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button(">", GUILayout.Width(28f), GUILayout.Height(22f)))
                            targetCore.StepSatelliteType(1);
                    }
                }

                GUILayout.Space(8f);

                // Footer action buttons
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Transmit Data", GUILayout.Height(26f)))
                        targetCore.TryTransmitData();

                    GUILayout.Space(8f);

                    if (GUILayout.Button("Close", GUILayout.Width(85f), GUILayout.Height(26f)))
                        Close();
                }
            }

            GUI.DragWindow();
        }

        private static List<ContractTargetEntry> CollectActiveContractTargets()
        {
            List<ContractTargetEntry> results = new List<ContractTargetEntry>();
            if (ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
                return results;

            foreach (Contract c in ContractSystem.Instance.Contracts)
            {
                if (c == null || c.ContractState != Contract.State.Active)
                    continue;

                string title = !string.IsNullOrEmpty(c.Title) ? c.Title : "Satellite Contract";
                if (title.Length > 26)
                    title = title.Substring(0, 23) + "...";

                foreach (ContractParameter param in c.AllParameters)
                {
                    if (param is satelliteCoreCheck satCheck && satCheck.State != ParameterState.Complete)
                    {
                        results.Add(new ContractTargetEntry
                        {
                            ContractTitle = title,
                            SatType = satCheck.TargetSatType ?? "Communication",
                            Frequency = satCheck.TargetFrequency
                        });
                    }
                }
            }

            return results;
        }

        private static string GetPositionFilePath()
        {
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            return Path.Combine(dir ?? string.Empty, PositionFileRelativePath);
        }

        private static void LoadSavedPositionIfNeeded()
        {
            if (positionLoaded)
                return;

            positionLoaded = true;
            string filePath = GetPositionFilePath();
            if (!File.Exists(filePath))
                return;

            ConfigNode root = ConfigNode.Load(filePath);
            ConfigNode node = root != null ? root.GetNode(PositionNodeName) : null;
            if (node == null || !node.HasValue("x") || !node.HasValue("y"))
                return;

            if (float.TryParse(node.GetValue("x"), NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(node.GetValue("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
            {
                // Clamp into current screen bounds in case old screen-space coords came from legacy MainCanvas
                if (x >= 0f && x <= Screen.width - 80f && y >= 0f && y <= Screen.height - 80f)
                {
                    windowRect.x = x;
                    windowRect.y = y;
                }
            }
        }

        private static void SaveWindowPosition()
        {
            string filePath = GetPositionFilePath();
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            ConfigNode cfg = new ConfigNode();
            ConfigNode node = cfg.AddNode(PositionNodeName);
            node.AddValue("x", windowRect.x.ToString(CultureInfo.InvariantCulture));
            node.AddValue("y", windowRect.y.ToString(CultureInfo.InvariantCulture));
            cfg.Save(filePath);
        }
    }
}
