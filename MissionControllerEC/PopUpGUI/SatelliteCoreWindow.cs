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
    /// Modern ClickThroughBlocker-backed Satellite / Probe Core telemetry and payload console.
    /// Styled to match ContractBuilderWindow, RevertWindow, and StageRecoveryEditorWindow.
    /// </summary>
    internal class SatelliteCoreWindow : MonoBehaviour
    {
        private const float WindowWidth = 480f;
        private const int WindowId = 48291737;
        private const string PositionFileRelativePath = "../PluginData/MceGUILocation2.dat";
        private const string PositionNodeName = "SatelliteUI";

        private struct ContractTargetEntry
        {
            public string ContractTitle;
            public string SatType;
            public float Frequency;
        }

        private static readonly string[] PayloadDescriptions =
        {
            "Relay & orbital comms transceiver",
            "GNSS timing & positioning beacon",
            "Atmospheric & storm telemetry",
            "Orbital science & spectrum array"
        };

        private static SatelliteCoreWindow instance;
        private static Rect windowRect = new Rect(
            (Screen.width - WindowWidth) * 0.5f,
            Mathf.Max(50f, (Screen.height - 520f) * 0.30f),
            WindowWidth,
            100f);
        private static bool positionLoaded;

        private MCESatelliteCore targetCore;
        private Vector2 targetsScrollPos;
        private bool stylesInitialized;

        private Texture2D windowBgTex;
        private Texture2D cardBgTex;
        private Texture2D mastheadBgTex;
        private Texture2D activeCardBgTex;
        private Texture2D pillOkBgTex;
        private Texture2D pillWarnBgTex;
        private Texture2D pillErrBgTex;
        private Texture2D pillInfoBgTex;
        private Texture2D whitePixelTex;
        private Texture2D[] payloadIcons;

        private GUIStyle windowStyle;
        private GUIStyle mastheadStyle;
        private GUIStyle cardStyle;
        private GUIStyle activeCardStyle;
        private GUIStyle mastTitleStyle;
        private GUIStyle mastSubStyle;
        private GUIStyle sectionStyle;
        private GUIStyle mutedStyle;
        private GUIStyle smallMutedStyle;
        private GUIStyle boldValueStyle;
        private GUIStyle freqValueStyle;
        private GUIStyle okStyle;
        private GUIStyle warnStyle;
        private GUIStyle lockedStyle;
        private GUIStyle pillOkStyle;
        private GUIStyle pillWarnStyle;
        private GUIStyle pillErrStyle;
        private GUIStyle pillInfoStyle;
        private GUIStyle cardBtnStyle;
        private GUIStyle cardBtnActiveStyle;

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

            DestroyTex(ref windowBgTex);
            DestroyTex(ref cardBgTex);
            DestroyTex(ref mastheadBgTex);
            DestroyTex(ref activeCardBgTex);
            DestroyTex(ref pillOkBgTex);
            DestroyTex(ref pillWarnBgTex);
            DestroyTex(ref pillErrBgTex);
            DestroyTex(ref pillInfoBgTex);
            DestroyTex(ref whitePixelTex);

            if (payloadIcons != null)
            {
                for (int i = 0; i < payloadIcons.Length; i++)
                    DestroyTex(ref payloadIcons[i]);
                payloadIcons = null;
            }

            if (instance == this)
                instance = null;
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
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

        private static Texture2D MakeSolidTex(Color col)
        {
            Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, col);
            t.Apply();
            return t;
        }

        private void InitStyles()
        {
            if (stylesInitialized)
                return;

            stylesInitialized = true;
            GUI.skin = HighLogic.Skin;

            windowBgTex = MakeSolidTex(new Color(0.10f, 0.12f, 0.15f, 0.97f));
            mastheadBgTex = MakeSolidTex(new Color(0.07f, 0.10f, 0.14f, 0.98f));
            cardBgTex = MakeSolidTex(new Color(0.07f, 0.09f, 0.12f, 0.92f));
            activeCardBgTex = MakeSolidTex(new Color(0.11f, 0.19f, 0.25f, 0.96f));
            pillOkBgTex = MakeSolidTex(new Color(0.13f, 0.34f, 0.20f, 0.95f));
            pillWarnBgTex = MakeSolidTex(new Color(0.38f, 0.28f, 0.08f, 0.95f));
            pillErrBgTex = MakeSolidTex(new Color(0.42f, 0.14f, 0.14f, 0.95f));
            pillInfoBgTex = MakeSolidTex(new Color(0.14f, 0.23f, 0.34f, 0.95f));
            whitePixelTex = MakeSolidTex(Color.white);

            payloadIcons = new[]
            {
                BuildPayloadIcon(0),
                BuildPayloadIcon(1),
                BuildPayloadIcon(2),
                BuildPayloadIcon(3)
            };

            windowStyle = new GUIStyle(HighLogic.Skin.window);
            windowStyle.normal.background = windowBgTex;
            windowStyle.onNormal.background = windowBgTex;
            windowStyle.focused.background = windowBgTex;
            windowStyle.onFocused.background = windowBgTex;
            windowStyle.active.background = windowBgTex;
            windowStyle.onActive.background = windowBgTex;
            windowStyle.padding = new RectOffset(12, 12, 26, 12);

            mastheadStyle = new GUIStyle(HighLogic.Skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
            mastheadStyle.normal.background = mastheadBgTex;

            cardStyle = new GUIStyle(HighLogic.Skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
            cardStyle.normal.background = cardBgTex;

            activeCardStyle = new GUIStyle(HighLogic.Skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
            activeCardStyle.normal.background = activeCardBgTex;

            mastTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.95f, 0.97f, 1f) }
            };

            mastSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.66f, 0.76f, 0.88f) }
            };

            sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                normal = { textColor = new Color(0.76f, 0.86f, 0.96f) }
            };

            mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.84f, 0.88f, 0.93f) }
            };

            smallMutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                wordWrap = true,
                normal = { textColor = new Color(0.65f, 0.72f, 0.80f) }
            };

            boldValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            freqValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.42f, 0.95f, 0.58f) }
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

            pillOkStyle = MakePillStyle(pillOkBgTex, new Color(0.48f, 0.98f, 0.60f));
            pillWarnStyle = MakePillStyle(pillWarnBgTex, new Color(1f, 0.84f, 0.32f));
            pillErrStyle = MakePillStyle(pillErrBgTex, new Color(1f, 0.55f, 0.48f));
            pillInfoStyle = MakePillStyle(pillInfoBgTex, new Color(0.55f, 0.85f, 1f));

            cardBtnStyle = new GUIStyle(HighLogic.Skin.button)
            {
                padding = new RectOffset(6, 6, 4, 4),
                alignment = TextAnchor.MiddleLeft
            };
            cardBtnStyle.normal.background = cardBgTex;
            cardBtnStyle.hover.background = activeCardBgTex;

            cardBtnActiveStyle = new GUIStyle(cardBtnStyle);
            cardBtnActiveStyle.normal.background = activeCardBgTex;
            cardBtnActiveStyle.hover.background = activeCardBgTex;
        }

        private static GUIStyle MakePillStyle(Texture2D bg, Color textCol)
        {
            GUIStyle s = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 3, 3)
            };
            s.normal.background = bg;
            s.normal.textColor = textCol;
            return s;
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
            List<ContractTargetEntry> activeTargets = CollectActiveContractTargets();

            using (new GUILayout.VerticalScope())
            {
                DrawMasthead(controlsLocked);
                GUILayout.Space(8f);
                DrawPayloadSelector(controlsLocked);
                GUILayout.Space(8f);
                DrawFrequencyAndLinkCard(activeTargets);
                GUILayout.Space(8f);
                DrawActiveTargetsCard(activeTargets);
                GUILayout.Space(10f);
                DrawFooter();
            }

            GUI.DragWindow();
        }

        private void DrawMasthead(bool controlsLocked)
        {
            string partTitle = targetCore.part != null && targetCore.part.partInfo != null
                ? targetCore.part.partInfo.title
                : "Satellite Core";

            using (new GUILayout.HorizontalScope(mastheadStyle))
            {
                Texture2D emblem = ContractBuilderVisuals.GetMceEmblem();
                if (emblem != null)
                    GUILayout.Label(emblem, GUILayout.Width(42f), GUILayout.Height(42f));

                GUILayout.Space(8f);

                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Label("SATELLITE TELEMETRY & PAYLOAD", mastTitleStyle);
                    GUILayout.Label(partTitle, mastSubStyle);
                }

                GUILayout.FlexibleSpace();

                using (new GUILayout.VerticalScope(GUILayout.Width(148f)))
                {
                    if (targetCore.dataLocked)
                        GUILayout.Label("DATA LOCKED", pillErrStyle, GUILayout.Height(20f));
                    else if (controlsLocked)
                        GUILayout.Label("IN FLIGHT (TYPE LOCKED)", pillWarnStyle, GUILayout.Height(20f));
                    else
                        GUILayout.Label("PRELAUNCH / UNLOCKED", pillOkStyle, GUILayout.Height(20f));

                    GUILayout.Space(3f);

                    Vessel v = targetCore.vessel != null ? targetCore.vessel : FlightGlobals.ActiveVessel;
                    bool inOrbit = HighLogic.LoadedSceneIsFlight && v != null && v.situation == Vessel.Situations.ORBITING;
                    string envText = !HighLogic.LoadedSceneIsFlight
                        ? "VAB / SPH EDITOR"
                        : (inOrbit ? "ORBITING • READY TO TX" : "FLIGHT • NOT IN ORBIT");
                    GUILayout.Label(envText, inOrbit ? pillInfoStyle : smallMutedStyle, GUILayout.Height(18f));
                }
            }
        }

        private void DrawPayloadSelector(bool controlsLocked)
        {
            using (new GUILayout.VerticalScope(cardStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("PAYLOAD CONFIGURATION", sectionStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(
                        controlsLocked ? "Locked after launch" : "Click a payload to equip",
                        smallMutedStyle);
                }

                GUILayout.Space(6f);

                for (int row = 0; row < 2; row++)
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        for (int col = 0; col < 2; col++)
                        {
                            int idx = row * 2 + col;
                            DrawPayloadCard(idx);
                            if (col == 0)
                                GUILayout.Space(6f);
                        }
                    }
                    if (row == 0)
                        GUILayout.Space(6f);
                }
            }
        }

        private void DrawPayloadCard(int idx)
        {
            string name = MCESatelliteCore.SattypeList[idx];
            bool selected = targetCore.sattypenumber == idx;
            GUIStyle style = selected ? cardBtnActiveStyle : cardBtnStyle;

            using (new GUILayout.HorizontalScope(style, GUILayout.Width(218f), GUILayout.Height(48f)))
            {
                if (payloadIcons != null && idx < payloadIcons.Length && payloadIcons[idx] != null)
                    GUILayout.Label(payloadIcons[idx], GUILayout.Width(36f), GUILayout.Height(36f));

                GUILayout.Space(4f);

                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Label(selected ? name + " [ACTIVE]" : name, selected ? okStyle : boldValueStyle);
                    GUILayout.Label(PayloadDescriptions[idx], smallMutedStyle);
                }
            }

            Rect cardRect = GUILayoutUtility.GetLastRect();
            if (selected)
                DrawRectBorder(cardRect, new Color(0.32f, 0.85f, 1f, 0.9f), 1.5f);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && cardRect.Contains(Event.current.mousePosition))
            {
                int delta = idx - targetCore.sattypenumber;
                if (delta != 0)
                    targetCore.StepSatelliteType(delta);
                Event.current.Use();
            }
        }

        private void DrawFrequencyAndLinkCard(List<ContractTargetEntry> activeTargets)
        {
            bool anyFreqMatch = false;
            for (int i = 0; i < activeTargets.Count; i++)
            {
                if (Math.Abs(targetCore.frequencyModulation - activeTargets[i].Frequency) < 0.05f)
                {
                    anyFreqMatch = true;
                    break;
                }
            }

            using (new GUILayout.VerticalScope(cardStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("RF FREQUENCY TUNER (1.0 – 50.0 MHz)", sectionStyle);
                    GUILayout.FlexibleSpace();
                    if (anyFreqMatch)
                        GUILayout.Label("FREQ LOCK", pillOkStyle, GUILayout.Width(76f), GUILayout.Height(20f));
                    GUILayout.Space(6f);
                    GUILayout.Label(
                        string.Format(CultureInfo.InvariantCulture, "{0:0.0} MHz", targetCore.frequencyModulation),
                        freqValueStyle,
                        GUILayout.Width(86f));
                }

                GUILayout.Space(6f);
                DrawSpectrumBar(activeTargets, anyFreqMatch);
                GUILayout.Space(6f);

                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("-5", GUILayout.Height(24f))) targetCore.AdjustFrequency(-5.0f);
                    if (GUILayout.Button("-1", GUILayout.Height(24f))) targetCore.AdjustFrequency(-1.0f);
                    if (GUILayout.Button("-0.5", GUILayout.Height(24f))) targetCore.AdjustFrequency(-0.5f);
                    if (GUILayout.Button("-0.1", GUILayout.Height(24f))) targetCore.AdjustFrequency(-0.1f);
                    if (GUILayout.Button("+0.1", GUILayout.Height(24f))) targetCore.AdjustFrequency(0.1f);
                    if (GUILayout.Button("+0.5", GUILayout.Height(24f))) targetCore.AdjustFrequency(0.5f);
                    if (GUILayout.Button("+1", GUILayout.Height(24f))) targetCore.AdjustFrequency(1.0f);
                    if (GUILayout.Button("+5", GUILayout.Height(24f))) targetCore.AdjustFrequency(5.0f);
                }

                GUILayout.Space(8f);

                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Ground Station Link:", mutedStyle, GUILayout.Width(135f));
                    string lockText = string.IsNullOrEmpty(MCESatelliteCore.GroundStationLockedText)
                        ? "Not Needed"
                        : MCESatelliteCore.GroundStationLockedText;

                    GUIStyle pill = lockText == "Locked"
                        ? pillOkStyle
                        : (lockText == "No Lock" || lockText == "NoLock")
                            ? pillErrStyle
                            : pillInfoStyle;

                    GUILayout.Label(lockText.ToUpperInvariant(), pill, GUILayout.Width(110f), GUILayout.Height(20f));
                    GUILayout.FlexibleSpace();
                }
            }
        }

        private void DrawSpectrumBar(List<ContractTargetEntry> activeTargets, bool anyFreqMatch)
        {
            Rect bar = GUILayoutUtility.GetRect(10f, 18f, GUILayout.ExpandWidth(true));
            if (whitePixelTex == null || Event.current.type != EventType.Repaint)
                return;

            GUI.color = new Color(0.04f, 0.06f, 0.08f, 1f);
            GUI.DrawTexture(bar, whitePixelTex);
            DrawRectBorder(bar, new Color(0.24f, 0.34f, 0.44f, 0.9f), 1f);

            GUI.color = new Color(0.22f, 0.30f, 0.38f, 0.7f);
            for (int f = 10; f <= 40; f += 10)
            {
                float tx = bar.x + ((f - 1f) / 49f) * bar.width;
                GUI.DrawTexture(new Rect(tx, bar.y + 4f, 1f, bar.height - 8f), whitePixelTex);
            }

            for (int i = 0; i < activeTargets.Count; i++)
            {
                float tf = Mathf.Clamp(activeTargets[i].Frequency, 1f, 50f);
                float mx = bar.x + ((tf - 1f) / 49f) * bar.width;
                GUI.color = new Color(1f, 0.80f, 0.25f, 0.95f);
                GUI.DrawTexture(new Rect(mx - 1.5f, bar.y + 1f, 3f, bar.height - 2f), whitePixelTex);
            }

            float cf = Mathf.Clamp(targetCore.frequencyModulation, 1f, 50f);
            float cx = bar.x + ((cf - 1f) / 49f) * bar.width;
            GUI.color = anyFreqMatch ? new Color(0.35f, 0.98f, 0.55f, 1f) : new Color(0.32f, 0.85f, 1f, 1f);
            GUI.DrawTexture(new Rect(cx - 2f, bar.y - 1f, 4f, bar.height + 2f), whitePixelTex);

            GUI.color = Color.white;
        }

        private void DrawActiveTargetsCard(List<ContractTargetEntry> activeTargets)
        {
            using (new GUILayout.VerticalScope(cardStyle))
            {
                GUILayout.Label("ACTIVE SATELLITE CONTRACT TARGETS", sectionStyle);
                GUILayout.Space(4f);

                if (activeTargets.Count == 0)
                {
                    GUILayout.Label("No active satellite data contracts.", mutedStyle);
                    return;
                }

                bool useScroll = activeTargets.Count > 2;
                if (useScroll)
                    targetsScrollPos = GUILayout.BeginScrollView(targetsScrollPos, GUILayout.Height(112f));

                foreach (ContractTargetEntry target in activeTargets)
                {
                    bool typeMatch = string.Equals(targetCore.satTypeDisplay, target.SatType, StringComparison.OrdinalIgnoreCase);
                    bool freqMatch = Math.Abs(targetCore.frequencyModulation - target.Frequency) < 0.05f;
                    bool allMatch = typeMatch && freqMatch;

                    int iconIdx = Array.FindIndex(MCESatelliteCore.SattypeList, t => string.Equals(t, target.SatType, StringComparison.OrdinalIgnoreCase));
                    using (new GUILayout.HorizontalScope(allMatch ? activeCardStyle : cardStyle))
                    {
                        if (iconIdx >= 0 && payloadIcons != null && iconIdx < payloadIcons.Length && payloadIcons[iconIdx] != null)
                            GUILayout.Label(payloadIcons[iconIdx], GUILayout.Width(28f), GUILayout.Height(28f));

                        GUILayout.Space(4f);

                        using (new GUILayout.VerticalScope())
                        {
                            GUILayout.Label(target.ContractTitle, boldValueStyle);
                            GUILayout.Label(
                                string.Format(CultureInfo.InvariantCulture, "{0}  •  Target {1:0.0} MHz", target.SatType, target.Frequency),
                                allMatch ? okStyle : smallMutedStyle);
                        }

                        GUILayout.FlexibleSpace();
                        GUILayout.Label(allMatch ? "READY" : "MATCH?", allMatch ? pillOkStyle : pillWarnStyle, GUILayout.Width(64f), GUILayout.Height(22f));
                        GUILayout.Space(4f);
                        if (GUILayout.Button("Sync", GUILayout.Width(54f), GUILayout.Height(24f)))
                            targetCore.ApplyContractTarget(target.SatType, target.Frequency);
                    }
                    GUILayout.Space(3f);
                }

                if (useScroll)
                    GUILayout.EndScrollView();
            }
        }

        private void DrawFooter()
        {
            Vessel v = targetCore.vessel != null ? targetCore.vessel : FlightGlobals.ActiveVessel;
            bool canTransmit = HighLogic.LoadedSceneIsFlight && v != null && v.situation == Vessel.Situations.ORBITING && !targetCore.dataLocked;

            using (new GUILayout.HorizontalScope())
            {
                Color prevBg = GUI.backgroundColor;
                if (canTransmit)
                    GUI.backgroundColor = new Color(0.35f, 0.90f, 0.52f, 1f);

                if (GUILayout.Button(canTransmit ? "Transmit Data (1-Shot)" : "Transmit Data (Orbit Required)", GUILayout.Height(30f)))
                    targetCore.TryTransmitData();

                GUI.backgroundColor = prevBg;
                GUILayout.Space(8f);

                if (GUILayout.Button("Close", GUILayout.Width(90f), GUILayout.Height(30f)))
                    Close();
            }
        }

        private void DrawRectBorder(Rect r, Color col, float thickness)
        {
            if (whitePixelTex == null || Event.current.type != EventType.Repaint)
                return;
            Color prev = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), whitePixelTex);
            GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), whitePixelTex);
            GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), whitePixelTex);
            GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), whitePixelTex);
            GUI.color = prev;
        }

        private static Texture2D BuildPayloadIcon(int typeIdx)
        {
            const int size = 36;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            Color bg = new Color(0.08f, 0.11f, 0.15f, 1f);
            Color border = new Color(0.24f, 0.34f, 0.46f, 1f);
            Color cyan = new Color(0.35f, 0.86f, 1f, 1f);
            Color gold = new Color(1f, 0.80f, 0.25f, 1f);
            Color emerald = new Color(0.38f, 0.92f, 0.56f, 1f);
            Color slate = new Color(0.76f, 0.84f, 0.94f, 1f);

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, (x == 0 || y == 0 || x == size - 1 || y == size - 1) ? border : bg);

            if (typeIdx == 0)
            {
                DrawDisc(tex, 11, 11, 5, slate);
                DrawLine(tex, 11, 11, 18, 18, gold);
                DrawArc(tex, 15, 15, 7, 10f, 80f, cyan);
                DrawArc(tex, 15, 15, 11, 12f, 78f, cyan);
                DrawArc(tex, 15, 15, 15, 15f, 75f, cyan);
            }
            else if (typeIdx == 1)
            {
                DrawRing(tex, 18, 18, 12, 1.3f, cyan);
                DrawDisc(tex, 18, 18, 4, slate);
                DrawDisc(tex, 18, 30, 2.5f, gold);
                DrawDisc(tex, 8, 12, 2.5f, gold);
                DrawDisc(tex, 28, 12, 2.5f, gold);
            }
            else if (typeIdx == 2)
            {
                DrawDisc(tex, 18, 18, 9, new Color(0.22f, 0.52f, 0.82f, 1f));
                DrawLine(tex, 11, 20, 25, 20, slate);
                DrawLine(tex, 12, 15, 24, 15, slate);
                DrawArc(tex, 18, 18, 13, 25f, 135f, emerald);
                DrawArc(tex, 18, 18, 15, 35f, 115f, cyan);
            }
            else
            {
                DrawDisc(tex, 18, 18, 3.2f, gold);
                DrawEllipseRing(tex, 18, 18, 13, 5, 0.55f, cyan);
                DrawEllipseRing(tex, 18, 18, 13, 5, -0.55f, emerald);
                DrawDisc(tex, 29, 23, 2f, slate);
            }

            tex.Apply();
            return tex;
        }

        private static void DrawDisc(Texture2D t, float cx, float cy, float r, Color c)
        {
            int minX = Mathf.Max(1, Mathf.FloorToInt(cx - r));
            int maxX = Mathf.Min(t.width - 2, Mathf.CeilToInt(cx + r));
            int minY = Mathf.Max(1, Mathf.FloorToInt(cy - r));
            int maxY = Mathf.Min(t.height - 2, Mathf.CeilToInt(cy + r));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy <= r * r) t.SetPixel(x, y, c);
                }
        }

        private static void DrawRing(Texture2D t, float cx, float cy, float r, float thick, Color c)
        {
            for (int y = 1; y < t.height - 1; y++)
                for (int x = 1; x < t.width - 1; x++)
                {
                    float d = Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r);
                    if (d <= thick) t.SetPixel(x, y, c);
                }
        }

        private static void DrawEllipseRing(Texture2D t, float cx, float cy, float rx, float ry, float angleRad, Color c)
        {
            float cos = Mathf.Cos(angleRad), sin = Mathf.Sin(angleRad);
            for (int a = 0; a < 120; a++)
            {
                float rad = a * Mathf.PI * 2f / 120f;
                float ex = Mathf.Cos(rad) * rx, ey = Mathf.Sin(rad) * ry;
                int px = Mathf.RoundToInt(cx + ex * cos - ey * sin);
                int py = Mathf.RoundToInt(cy + ex * sin + ey * cos);
                if (px > 0 && px < t.width - 1 && py > 0 && py < t.height - 1)
                    t.SetPixel(px, py, c);
            }
        }

        private static void DrawArc(Texture2D t, float cx, float cy, float r, float a0Deg, float a1Deg, Color c)
        {
            for (float a = a0Deg; a <= a1Deg; a += 2f)
            {
                float rad = a * Mathf.Deg2Rad;
                int px = Mathf.RoundToInt(cx + Mathf.Cos(rad) * r);
                int py = Mathf.RoundToInt(cy + Mathf.Sin(rad) * r);
                if (px > 0 && px < t.width - 1 && py > 0 && py < t.height - 1)
                    t.SetPixel(px, py, c);
            }
        }

        private static void DrawLine(Texture2D t, int x0, int y0, int x1, int y1, Color c)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps == 0) return;
            for (int i = 0; i <= steps; i++)
            {
                int px = Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)steps));
                int py = Mathf.RoundToInt(Mathf.Lerp(y0, y1, i / (float)steps));
                if (px > 0 && px < t.width - 1 && py > 0 && py < t.height - 1)
                    t.SetPixel(px, py, c);
            }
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
                if (title.Length > 38)
                    title = title.Substring(0, 35) + "...";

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
            string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            return Path.GetFullPath(Path.Combine(dllDir, PositionFileRelativePath));
        }

        private static void LoadSavedPositionIfNeeded()
        {
            if (positionLoaded)
                return;

            positionLoaded = true;
            try
            {
                string path = GetPositionFilePath();
                if (!File.Exists(path))
                    return;

                ConfigNode root = ConfigNode.Load(path);
                if (root == null)
                    return;

                ConfigNode node = root.GetNode(PositionNodeName);
                if (node == null)
                    return;

                float x = windowRect.x;
                float y = windowRect.y;
                if (node.HasValue("x")) float.TryParse(node.GetValue("x"), NumberStyles.Float, CultureInfo.InvariantCulture, out x);
                if (node.HasValue("y")) float.TryParse(node.GetValue("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out y);

                windowRect.x = Mathf.Clamp(x, 0f, Mathf.Max(0f, Screen.width - WindowWidth));
                windowRect.y = Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - 140f));
            }
            catch
            {
                // Keep default centered position if config read fails.
            }
        }

        private static void SaveWindowPosition()
        {
            try
            {
                string path = GetPositionFilePath();
                ConfigNode root = File.Exists(path) ? (ConfigNode.Load(path) ?? new ConfigNode()) : new ConfigNode();
                ConfigNode node = root.GetNode(PositionNodeName) ?? root.AddNode(PositionNodeName);

                node.SetValue("x", windowRect.x.ToString("0.##", CultureInfo.InvariantCulture), true);
                node.SetValue("y", windowRect.y.ToString("0.##", CultureInfo.InvariantCulture), true);

                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                root.Save(path);
            }
            catch
            {
                // Ignore non-critical window position save failures.
            }
        }
    }
}
