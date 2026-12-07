using System;
using ClickThroughFix;
using KSP.Localization;
using KSP.UI.Screens;
using ToolbarControl_NS;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC
{
    /// <summary>
    /// Modernized MCE3 ClickThroughBlocker-backed Revert confirmation window and post-revert charge processor,
    /// matching the dark-slate dossier styling with live flight telemetry, surcharge tier indicators, and
    /// balance-after-revert preview.
    /// </summary>
    internal class RevertWindow : MonoBehaviour
    {
        private const float WindowWidth = 460f;
        private const float WindowHeight = 380f;
        private const int WindowId = 48291735;

        private const double LowAltitudeSurchargeRate = 0.05;
        private const double HighAltitudeSurchargeRate = 0.10;
        private const double OrbitSurchargeRate = 0.15;
        private const double HighAltitudeThresholdMeters = 10000.0;

        internal struct RevertQuote
        {
            public string VesselName;
            public string BodyName;
            public string SituationLabel;
            public int TierIndex; // 0=Free/Prelaunch, 1=LowAlt, 2=HighAlt, 3=Orbit
            public int PartCount;
            public double AltitudeMeters;
            public double SpeedMs;
            public double VesselValue;
            public int RatePercent;
            public double VesselCharge;
            public double AltitudeSurchargeRate;
            public double AltitudeCharge;
            public double OrbitSurchargeRate;
            public double OrbitCharge;
            public double TotalCharge;
            public bool IsPrelaunch;
            public bool IsCareer;
            public bool CanRevert;
            public bool CanRevertToLaunch;
            public EditorFacility LaunchFacility;
        }

        private static RevertWindow instance;
        private static Texture2D windowBgTex;
        private static Texture2D boxBgTex;
        private static Texture2D headerBgTex;
        private static Texture2D tierActiveTex;
        private static Texture2D dividerTexture;
        private static Texture2D revertIconTex;
        private static bool iconSearched;
        private static Rect windowRect = new Rect(
            (Screen.width - WindowWidth) * 0.5f,
            (Screen.height - WindowHeight) * 0.5f,
            WindowWidth,
            WindowHeight);
        private static bool hasPendingCharge;
        private static RevertQuote pendingQuote;

        private ToolbarControl toolbarButton;
        private RevertQuote quote;
        private bool stylesInitialized;
        private bool showUiStyle;
        private MceUiTheme lastStyleTheme;
        private GUIStyle windowStyle;
        private GUIStyle boxStyle;
        private GUIStyle headerBoxStyle;
        private GUIStyle tierActiveStyle;
        private GUIStyle mastheadStyle;
        private GUIStyle subtitleCyanStyle;
        private GUIStyle headerTitleStyle;
        private GUIStyle subLabelStyle;
        private GUIStyle rowLabelStyle;
        private GUIStyle rowValueStyle;
        private GUIStyle totalLabelStyle;
        private GUIStyle totalValueStyle;
        private GUIStyle okValueStyle;
        private GUIStyle warningStyle;
        private GUIStyle tierIdleStyle;
        private GUIStyle tierHighlightStyle;
        private GUIStyle dividerStyle;

        internal static bool IsOpen => instance != null;
        internal static bool IsExecutingApprovedRevert { get; private set; }

        internal static void Open(ToolbarControl toolbarBtn)
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT)
                return;

            if (instance != null)
            {
                instance.toolbarButton = toolbarBtn;
                instance.RefreshQuote();
                return;
            }

            GameObject host = new GameObject("MCE_RevertWindow");
            instance = host.AddComponent<RevertWindow>();
            instance.toolbarButton = toolbarBtn;
            instance.RefreshQuote();
        }

        internal static void Close()
        {
            if (instance == null)
                return;

            RevertWindow closing = instance;
            instance = null;

            if (closing.toolbarButton != null)
                closing.toolbarButton.SetFalse();

            HarmonyRevertPatch.ClearRevertingDialogsAndMessages();
            Destroy(closing.gameObject);
        }

        /// <summary>
        /// Applies pending revert charges after FlightDriver.RevertToPrelaunch reloads the prelaunch save into the Editor.
        /// Deducting funds prior to RevertToPrelaunch would be wiped out by KSP's save rollback.
        /// </summary>
        internal static void ApplyPendingChargeIfNeeded()
        {
            if (!hasPendingCharge || (HighLogic.LoadedScene != GameScenes.EDITOR && HighLogic.LoadedScene != GameScenes.FLIGHT))
                return;

            RevertQuote charged = pendingQuote;
            hasPendingCharge = false;
            pendingQuote = default(RevertQuote);

            if (charged.IsCareer && Funding.Instance != null && charged.TotalCharge > 0)
            {
                Funding.Instance.AddFunds(-charged.TotalCharge, TransactionReasons.Progression);
                ScreenMessages.PostScreenMessage(
                    string.Format("Mission Controller Revert Charge: -${0:N0}", charged.TotalCharge),
                    6f,
                    ScreenMessageStyle.UPPER_CENTER);
            }

            if (!charged.IsPrelaunch)
                SendRevertReceipt(charged);
        }

        private void Awake()
        {
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);

            DestroyTex(ref windowBgTex);
            DestroyTex(ref boxBgTex);
            DestroyTex(ref headerBgTex);
            DestroyTex(ref tierActiveTex);
            DestroyTex(ref dividerTexture);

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

        private void RefreshQuote()
        {
            quote = CalculateRevertQuote();
            windowRect.height = 0f;
        }

        private static Texture2D GetRevertIcon()
        {
            if (iconSearched)
                return revertIconTex;

            iconSearched = true;
            if (GameDatabase.Instance != null)
            {
                revertIconTex = GameDatabase.Instance.GetTexture("Missioncontroller/PluginData/MCERevert", false)
                             ?? GameDatabase.Instance.GetTexture("Missioncontroller/PluginData/MCEStockToolbar", false);
            }

            if (revertIconTex == null)
                revertIconTex = ContractBuilderVisuals.GetMceEmblem();

            return revertIconTex;
        }

        internal static RevertQuote CalculateRevertQuote()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            int ratePercent = settings != null ? Math.Max(0, settings.MCERevertCost) : 10;
            bool isCareer = HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER;

            RevertQuote result = new RevertQuote
            {
                VesselName = vessel != null ? vessel.vesselName : "Unknown Vessel",
                BodyName = (vessel != null && vessel.mainBody != null) ? vessel.mainBody.bodyName : "Unknown",
                RatePercent = ratePercent,
                IsCareer = isCareer,
                CanRevert = FlightDriver.CanRevertToPrelaunch,
                CanRevertToLaunch = FlightDriver.CanRevertToPostInit,
                LaunchFacility = ResolveLaunchFacility(vessel)
            };

            if (vessel == null)
            {
                result.SituationLabel = "No Active Vessel";
                return result;
            }

            result.AltitudeMeters = Math.Max(0.0, vessel.altitude);
            result.SpeedMs = (vessel.situation == Vessel.Situations.ORBITING || vessel.situation == Vessel.Situations.ESCAPING || vessel.situation == Vessel.Situations.SUB_ORBITAL)
                ? vessel.obt_speed
                : vessel.srfSpeed;

            double rawVesselCost = 0;
            int partCount = 0;
            if (vessel.protoVessel != null && vessel.protoVessel.protoPartSnapshots != null)
            {
                partCount = vessel.protoVessel.protoPartSnapshots.Count;
                foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
                {
                    if (pps == null || pps.partInfo == null)
                        continue;

                    float dryCost, fuelCost;
                    ShipConstruction.GetPartCosts(pps, pps.partInfo, out dryCost, out fuelCost);
                    rawVesselCost += Math.Max(0f, dryCost) + Math.Max(0f, fuelCost);
                }
            }
            else if (vessel.Parts != null)
            {
                partCount = vessel.Parts.Count;
            }

            result.PartCount = partCount;
            result.VesselValue = Math.Round(rawVesselCost, MidpointRounding.AwayFromZero);

            if (vessel.situation == Vessel.Situations.PRELAUNCH)
            {
                result.IsPrelaunch = true;
                result.TierIndex = 0;
                result.SituationLabel = "Prelaunch (Pad Hold)";
                return result;
            }

            if (!isCareer)
            {
                result.TierIndex = 0;
                result.SituationLabel = FormatSituation(vessel);
                return result;
            }

            result.VesselCharge = Math.Round(result.VesselValue * (ratePercent / 100.0), MidpointRounding.AwayFromZero);

            if (vessel.situation == Vessel.Situations.ORBITING || vessel.situation == Vessel.Situations.ESCAPING)
            {
                result.TierIndex = 3;
                result.SituationLabel = vessel.situation == Vessel.Situations.ESCAPING ? "Escaping SOI" : "In Orbit";
                result.OrbitSurchargeRate = OrbitSurchargeRate;
                result.OrbitCharge = Math.Round(result.VesselCharge * OrbitSurchargeRate, MidpointRounding.AwayFromZero);
            }
            else if (vessel.altitude > HighAltitudeThresholdMeters)
            {
                result.TierIndex = 2;
                result.SituationLabel = string.Format("High Altitude ({0:N0} m)", vessel.altitude);
                result.AltitudeSurchargeRate = HighAltitudeSurchargeRate;
                result.AltitudeCharge = Math.Round(result.VesselCharge * HighAltitudeSurchargeRate, MidpointRounding.AwayFromZero);
            }
            else
            {
                result.TierIndex = 1;
                result.SituationLabel = string.Format("Low Altitude / Surface ({0:N0} m)", Math.Max(0.0, vessel.altitude));
                result.AltitudeSurchargeRate = LowAltitudeSurchargeRate;
                result.AltitudeCharge = Math.Round(result.VesselCharge * LowAltitudeSurchargeRate, MidpointRounding.AwayFromZero);
            }

            result.TotalCharge = result.VesselCharge + result.AltitudeCharge + result.OrbitCharge;

            Log.Info(string.Format(
                "Revert Quote [{0}]: Value=${1:N0}, VesselFee=${2:N0} ({3}%), Alt=${4:N0}, Orbit=${5:N0}, Total=${6:N0}",
                result.VesselName, result.VesselValue, result.VesselCharge, result.RatePercent,
                result.AltitudeCharge, result.OrbitCharge, result.TotalCharge));

            return result;
        }

        private static EditorFacility ResolveLaunchFacility(Vessel vessel)
        {
            if (ShipConstruction.ShipType == EditorFacility.VAB || ShipConstruction.ShipType == EditorFacility.SPH)
                return ShipConstruction.ShipType;

            string site = !string.IsNullOrEmpty(FlightDriver.LaunchSiteName)
                ? FlightDriver.LaunchSiteName
                : (vessel != null ? vessel.launchedFrom : string.Empty);

            if (!string.IsNullOrEmpty(site) &&
                (site.IndexOf("Runway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 site.IndexOf("Airfield", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 site.IndexOf("SPH", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return EditorFacility.SPH;
            }

            if (EditorDriver.editorFacility == EditorFacility.SPH || EditorDriver.editorFacility == EditorFacility.VAB)
                return EditorDriver.editorFacility;

            return EditorFacility.VAB;
        }

        private static string FormatSituation(Vessel vessel)
        {
            switch (vessel.situation)
            {
                case Vessel.Situations.ORBITING:
                    return "In Orbit";
                case Vessel.Situations.ESCAPING:
                    return "Escaping SOI";
                case Vessel.Situations.SUB_ORBITAL:
                    return "Sub-Orbital";
                case Vessel.Situations.FLYING:
                    return "In Flight";
                case Vessel.Situations.LANDED:
                    return "Landed";
                case Vessel.Situations.SPLASHED:
                    return "Splashed";
                default:
                    return vessel.situation.ToString();
            }
        }

        private static void SendRevertReceipt(RevertQuote charged)
        {
            if (MessageSystem.Instance == null)
                return;

            string body;
            if (!charged.IsCareer)
            {
                body = string.Format(
                    "Reverted vessel: {0}\nSituation: {1}\n\nNo Funds were charged (Science / non-Career mode).",
                    charged.VesselName,
                    charged.SituationLabel);
            }
            else
            {
                body = string.Format(
                    "Reverted vessel: {0}\n" +
                    "Situation: {1}\n" +
                    "Vessel Value: ${2:N0}\n\n" +
                    "Simulation Fee ({3}%): ${4:N0}\n" +
                    "Altitude Surcharge (+{5:0}%): ${6:N0}\n" +
                    "Orbit Surcharge (+{7:0}%): ${8:N0}\n" +
                    "----------------------------\n" +
                    "Total Charges: ${9:N0}",
                    charged.VesselName,
                    charged.SituationLabel,
                    charged.VesselValue,
                    charged.RatePercent,
                    charged.VesselCharge,
                    charged.AltitudeSurchargeRate * 100.0,
                    charged.AltitudeCharge,
                    charged.OrbitSurchargeRate * 100.0,
                    charged.OrbitCharge,
                    charged.TotalCharge);
            }

            MessageSystem.Message msg = new MessageSystem.Message(
                "Revert Charges",
                body,
                MessageSystemButton.MessageButtonColor.ORANGE,
                MessageSystemButton.ButtonIcons.MESSAGE);
            MessageSystem.Instance.AddMessage(msg);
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

            windowBgTex = MakeTex(windowBgTex, new Color(0.10f, 0.12f, 0.16f, 0.97f));
            boxBgTex = MakeTex(boxBgTex, new Color(0.06f, 0.08f, 0.11f, 0.92f));
            headerBgTex = MakeTex(headerBgTex, new Color(0.08f, 0.13f, 0.19f, 0.96f));
            tierActiveTex = MakeTex(tierActiveTex, new Color(0.16f, 0.25f, 0.35f, 0.98f));
            dividerTexture = MakeTex(dividerTexture, new Color(0.45f, 0.65f, 0.85f, 0.28f));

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

            headerBoxStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
                headerBoxStyle.normal.background = headerBgTex;
            headerBoxStyle.padding = new RectOffset(10, 10, 8, 8);

            tierActiveStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
                tierActiveStyle.normal.background = tierActiveTex;
            else if (theme == MceUiTheme.VanillaKspUi)
                tierActiveStyle.normal.background = HighLogic.Skin.button.onNormal.background;
            tierActiveStyle.padding = new RectOffset(4, 4, 4, 4);

            mastheadStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                normal = { textColor = Color.white }
            };

            subtitleCyanStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.86f, 1f) }
            };

            headerTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            subLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.76f, 0.83f, 0.90f) }
            };

            rowLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.86f, 0.90f, 0.95f) }
            };

            rowValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = Color.white }
            };

            totalLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            };

            totalValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(1f, 0.84f, 0.32f) }
            };

            okValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.42f, 0.95f, 0.55f) }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.45f, 0.35f) }
            };

            tierIdleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.55f, 0.62f, 0.70f) }
            };

            tierHighlightStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.85f, 0.35f) }
            };

            dividerStyle = new GUIStyle
            {
                normal = { background = dividerTexture },
                margin = new RectOffset(2, 2, 5, 5),
                fixedHeight = 1f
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
            InitStyles();
            GUI.skin = ContractBuilderVisuals.CurrentUiTheme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            string title = Localizer.Format("#autoLOC_MCE_MissionControllerRevertLabel");
            if (string.IsNullOrEmpty(title))
                title = "Mission Controller — Simulation Rollback";

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                showUiStyle ? (GUI.WindowFunction)DrawUiStyleView : DrawWindow,
                showUiStyle ? "Mission Controller — UI Style" : title,
                windowStyle,
                GUILayout.Width(WindowWidth));
        }

        private void DrawUiStyleView(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope(headerBoxStyle))
                {
                    GUILayout.Label("Mission Controller — Choose UI Style", headerTitleStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("<- Back to Revert", GUILayout.Width(135f), GUILayout.Height(24f)))
                        showUiStyle = false;
                }

                GUILayout.Space(8f);
                ContractBuilderVisuals.DrawUiThemeSelector(boxStyle, headerTitleStyle, subLabelStyle, GUI.skin.button);
            }

            GUI.DragWindow();
        }

        private void DrawWindow(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                DrawMasthead();
                GUILayout.Space(4f);

                DrawTelemetryAndTierStrip();
                GUILayout.Space(4f);

                DrawCostLedger();
                GUILayout.Space(6f);

                DrawActions();
            }

            GUI.DragWindow();
        }

        private void DrawMasthead()
        {
            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D icon = GetRevertIcon();
                    Rect iconRect = GUILayoutUtility.GetRect(38f, 38f, GUILayout.Width(38f), GUILayout.Height(38f));
                    if (icon != null)
                        GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);

                    GUILayout.Space(8f);

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label("FLIGHT SIMULATION ROLLBACK", subtitleCyanStyle);
                        GUILayout.Label(quote.VesselName, headerTitleStyle);
                        GUILayout.Label(
                            string.Format("Body: {0}  •  Status: {1}", quote.BodyName, quote.SituationLabel),
                            subLabelStyle);
                    }
                }
            }
        }

        private void DrawTelemetryAndTierStrip()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(
                        string.Format("Altitude: {0:N0} m   •   Speed: {1:N1} m/s   •   Parts: {2}",
                            quote.AltitudeMeters, quote.SpeedMs, quote.PartCount),
                        subLabelStyle);
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    DrawTierPill("PRELAUNCH\nFree", quote.TierIndex == 0);
                    GUILayout.Space(3f);
                    DrawTierPill("LOW ALT\n+5% fee", quote.TierIndex == 1);
                    GUILayout.Space(3f);
                    DrawTierPill("HIGH (>10km)\n+10% fee", quote.TierIndex == 2);
                    GUILayout.Space(3f);
                    DrawTierPill("ORBITAL\n+15% fee", quote.TierIndex == 3);
                }
            }
        }

        private void DrawTierPill(string text, bool active)
        {
            using (new GUILayout.VerticalScope(active ? tierActiveStyle : boxStyle))
            {
                GUILayout.Label(text, active ? tierHighlightStyle : tierIdleStyle);
            }
        }

        private void DrawCostLedger()
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                DrawRow("Vessel Valuation:", string.Format("${0:N0}", quote.VesselValue));

                if (!quote.IsCareer)
                {
                    GUILayout.Space(2f);
                    GUILayout.Label("Funds are not charged in Science or Sandbox modes.", subLabelStyle);
                }
                else if (quote.IsPrelaunch)
                {
                    GUILayout.Space(2f);
                    GUILayout.Label("Vessel has not left the pad — reverting to editor is free.", subLabelStyle);
                }
                else
                {
                    DrawRow(
                        string.Format("Base Simulation Fee ({0}%):", quote.RatePercent),
                        string.Format("-${0:N0}", quote.VesselCharge));
                    DrawRow(
                        string.Format("Altitude Surcharge (+{0:0}%):", quote.AltitudeSurchargeRate * 100.0),
                        quote.AltitudeCharge > 0 ? string.Format("-${0:N0}", quote.AltitudeCharge) : "$0");
                    DrawRow(
                        string.Format("Orbit Surcharge (+{0:0}%):", quote.OrbitSurchargeRate * 100.0),
                        quote.OrbitCharge > 0 ? string.Format("-${0:N0}", quote.OrbitCharge) : "$0");
                }

                GUILayout.Box(GUIContent.none, dividerStyle, GUILayout.ExpandWidth(true), GUILayout.Height(1f));

                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("TOTAL REVERT COST:", totalLabelStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(
                        quote.TotalCharge > 0 ? string.Format("-${0:N0}", quote.TotalCharge) : "$0 (FREE)",
                        quote.TotalCharge > 0 ? totalValueStyle : okValueStyle);
                }

                if (quote.IsCareer && Funding.Instance != null)
                {
                    double currentFunds = Funding.Instance.Funds;
                    double afterFunds = currentFunds - quote.TotalCharge;
                    DrawRow("Available Funds:", string.Format("${0:N0}", currentFunds));

                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Balance After Revert:", rowLabelStyle);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(
                            string.Format("${0:N0}", afterFunds),
                            afterFunds >= 0 ? okValueStyle : warningStyle);
                    }

                    if (afterFunds < 0)
                    {
                        GUILayout.Space(2f);
                        GUILayout.Label("Warning: Revert cost exceeds your available Funds!", warningStyle);
                    }
                }
            }
        }

        private void DrawActions()
        {
            if (!quote.CanRevert && !quote.CanRevertToLaunch)
            {
                GUILayout.Label(
                    "Revert is unavailable for this flight (already saved/reloaded or disabled).",
                    warningStyle);
                GUILayout.Space(6f);
                if (GUILayout.Button("Close", GUILayout.Height(30f)))
                    Close();
                return;
            }

            string feeTag = quote.TotalCharge > 0
                ? string.Format("-${0:N0}", quote.TotalCharge)
                : "Free";

            bool isSph = quote.LaunchFacility == EditorFacility.SPH;
            string editorLabel = isSph
                ? string.Format("Revert to SPH ({0})", feeTag)
                : string.Format("Revert to VAB ({0})", feeTag);
            string launchLabel = isSph
                ? string.Format("Revert to Runway ({0})", feeTag)
                : string.Format("Revert to Launchpad ({0})", feeTag);

            using (new GUILayout.HorizontalScope())
            {
                GUI.enabled = quote.CanRevert;
                if (GUILayout.Button(editorLabel, GUILayout.Height(32f)))
                    ExecuteRevert(quote.LaunchFacility);

                GUILayout.Space(6f);

                GUI.enabled = quote.CanRevertToLaunch;
                if (GUILayout.Button(launchLabel, GUILayout.Height(32f)))
                    ExecuteRevertToLaunch();
                GUI.enabled = true;
            }

            GUILayout.Space(4f);

            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh Quote", GUILayout.Width(115f), GUILayout.Height(26f)))
                    RefreshQuote();

                if (GUILayout.Button("UI Style...", GUILayout.Width(90f), GUILayout.Height(26f)))
                    showUiStyle = true;

                if (GUILayout.Button(Localizer.Format("#autoLOC_MCE_Exit_Button_WithoutReverting"), GUILayout.Height(26f)))
                    Close();
            }
        }

        private void DrawRow(string label, string value)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(label, rowLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(value, rowValueStyle);
            }
        }

        private void ExecuteRevert(EditorFacility facility)
        {
            RefreshQuote();
            if (!quote.CanRevert)
                return;

            pendingQuote = quote;
            hasPendingCharge = true;

            Close();
            try
            {
                IsExecutingApprovedRevert = true;
                FlightDriver.RevertToPrelaunch(facility);
            }
            finally
            {
                IsExecutingApprovedRevert = false;
            }
        }

        private void ExecuteRevertToLaunch()
        {
            RefreshQuote();
            if (!quote.CanRevertToLaunch)
                return;

            pendingQuote = quote;
            hasPendingCharge = true;

            Close();
            try
            {
                IsExecutingApprovedRevert = true;
                FlightDriver.RevertToLaunch();
            }
            finally
            {
                IsExecutingApprovedRevert = false;
            }
        }
    }
}
