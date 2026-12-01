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
    /// Modern ClickThroughBlocker-backed Revert confirmation window and post-revert charge processor.
    /// </summary>
    internal class RevertWindow : MonoBehaviour
    {
        private const float WindowWidth = 390f;
        private const float WindowHeight = 320f;
        private const int WindowId = 48291735;

        private const double LowAltitudeSurchargeRate = 0.05;
        private const double HighAltitudeSurchargeRate = 0.10;
        private const double OrbitSurchargeRate = 0.15;
        private const double HighAltitudeThresholdMeters = 10000.0;

        internal struct RevertQuote
        {
            public string VesselName;
            public string SituationLabel;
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
        }

        private static RevertWindow instance;
        private static Texture2D windowBgTex;
        private static Texture2D boxBgTex;
        private static Texture2D dividerTexture;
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
        private GUIStyle windowStyle;
        private GUIStyle boxStyle;
        private GUIStyle headerTitleStyle;
        private GUIStyle subLabelStyle;
        private GUIStyle rowLabelStyle;
        private GUIStyle rowValueStyle;
        private GUIStyle totalLabelStyle;
        private GUIStyle totalValueStyle;
        private GUIStyle warningStyle;
        private GUIStyle dividerStyle;

        internal static bool IsOpen => instance != null;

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

            Destroy(closing.gameObject);
        }

        /// <summary>
        /// Applies pending revert charges after FlightDriver.RevertToPrelaunch reloads the prelaunch save into the Editor.
        /// Deducting funds prior to RevertToPrelaunch would be wiped out by KSP's save rollback.
        /// </summary>
        internal static void ApplyPendingChargeIfNeeded()
        {
            if (!hasPendingCharge || HighLogic.LoadedScene != GameScenes.EDITOR)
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
            if (dividerTexture != null)
            {
                Destroy(dividerTexture);
                dividerTexture = null;
            }

            if (instance == this)
                instance = null;
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            Close();
        }

        private void RefreshQuote()
        {
            quote = CalculateRevertQuote();
            // Reset height so GUILayoutWindow sizes snugly to the current state.
            windowRect.height = 0f;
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
                RatePercent = ratePercent,
                IsCareer = isCareer,
                CanRevert = FlightDriver.CanRevertToPrelaunch
            };

            if (vessel == null)
            {
                result.SituationLabel = "No Active Vessel";
                return result;
            }

            double rawVesselCost = 0;
            if (vessel.protoVessel != null && vessel.protoVessel.protoPartSnapshots != null)
            {
                foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
                {
                    if (pps == null || pps.partInfo == null)
                        continue;

                    float dryCost, fuelCost;
                    ShipConstruction.GetPartCosts(pps, pps.partInfo, out dryCost, out fuelCost);
                    rawVesselCost += Math.Max(0f, dryCost) + Math.Max(0f, fuelCost);
                }
            }

            result.VesselValue = Math.Round(rawVesselCost, MidpointRounding.AwayFromZero);

            if (vessel.situation == Vessel.Situations.PRELAUNCH)
            {
                result.IsPrelaunch = true;
                result.SituationLabel = "Prelaunch (No Charge)";
                return result;
            }

            if (!isCareer)
            {
                result.SituationLabel = FormatSituation(vessel);
                return result;
            }

            result.VesselCharge = Math.Round(result.VesselValue * (ratePercent / 100.0), MidpointRounding.AwayFromZero);

            if (vessel.situation == Vessel.Situations.ORBITING || vessel.situation == Vessel.Situations.ESCAPING)
            {
                result.SituationLabel = vessel.situation == Vessel.Situations.ESCAPING ? "Escaping SOI" : "In Orbit";
                result.OrbitSurchargeRate = OrbitSurchargeRate;
                result.OrbitCharge = Math.Round(result.VesselCharge * OrbitSurchargeRate, MidpointRounding.AwayFromZero);
            }
            else if (vessel.altitude > HighAltitudeThresholdMeters)
            {
                result.SituationLabel = string.Format("High Altitude ({0:N0} m)", vessel.altitude);
                result.AltitudeSurchargeRate = HighAltitudeSurchargeRate;
                result.AltitudeCharge = Math.Round(result.VesselCharge * HighAltitudeSurchargeRate, MidpointRounding.AwayFromZero);
            }
            else
            {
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

            headerTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 14,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            subLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                normal = { textColor = new Color(0.84f, 0.88f, 0.93f) }
            };

            rowLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.88f, 0.91f, 0.95f) }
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
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(1f, 0.85f, 0.35f) }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.45f, 0.35f) }
            };

            if (dividerTexture == null)
            {
                dividerTexture = new Texture2D(1, 1);
                dividerTexture.SetPixel(0, 0, new Color(1f, 1f, 1f, 0.25f));
                dividerTexture.Apply();
            }
            dividerStyle = new GUIStyle
            {
                normal = { background = dividerTexture },
                margin = new RectOffset(4, 4, 4, 4),
                fixedHeight = 1f
            };
        }

        private void OnGUI()
        {
            InitStyles();
            GUI.skin = HighLogic.Skin;

            string title = Localizer.Format("#autoLOC_MCE_MissionControllerRevertLabel");
            if (string.IsNullOrEmpty(title))
                title = "Mission Controller Revert";

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                title,
                windowStyle,
                GUILayout.Width(WindowWidth));
        }

        private void DrawWindow(int id)
        {
            using (new GUILayout.VerticalScope())
            {
                // Vessel & situation header
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    GUILayout.Label(quote.VesselName, headerTitleStyle);
                    GUILayout.Label("Flight Status: " + quote.SituationLabel, subLabelStyle);
                }

                GUILayout.Space(4f);

                // Cost breakdown
                using (new GUILayout.VerticalScope(boxStyle))
                {
                    DrawRow("Vessel Value:", string.Format("${0:N0}", quote.VesselValue));

                    if (!quote.IsCareer)
                    {
                        GUILayout.Space(2f);
                        GUILayout.Label("Funds are not charged in non-Career modes.", subLabelStyle);
                    }
                    else if (quote.IsPrelaunch)
                    {
                        GUILayout.Space(2f);
                        GUILayout.Label("Vessel has not launched — revert is free.", subLabelStyle);
                    }
                    else
                    {
                        DrawRow(
                            string.Format("Simulation Fee ({0}%):", quote.RatePercent),
                            string.Format("${0:N0}", quote.VesselCharge));
                        DrawRow(
                            string.Format("Altitude Surcharge (+{0:0}%):", quote.AltitudeSurchargeRate * 100.0),
                            string.Format("${0:N0}", quote.AltitudeCharge));
                        DrawRow(
                            string.Format("Orbit Surcharge (+{0:0}%):", quote.OrbitSurchargeRate * 100.0),
                            string.Format("${0:N0}", quote.OrbitCharge));
                    }

                    GUILayout.Box(GUIContent.none, dividerStyle, GUILayout.ExpandWidth(true), GUILayout.Height(1f));

                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Total Revert Cost:", totalLabelStyle);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(string.Format("${0:N0}", quote.TotalCharge), totalValueStyle);
                    }

                    if (quote.IsCareer && Funding.Instance != null)
                    {
                        double currentFunds = Funding.Instance.Funds;
                        DrawRow("Available Funds:", string.Format("${0:N0}", currentFunds));
                        if (quote.TotalCharge > currentFunds)
                        {
                            GUILayout.Space(2f);
                            GUILayout.Label("Warning: Revert cost exceeds your available Funds.", warningStyle);
                        }
                    }
                }

                GUILayout.Space(6f);

                // Action buttons
                if (!quote.CanRevert)
                {
                    GUILayout.Label(
                        "Revert to Prelaunch is unavailable for this flight (already saved/reloaded or disabled).",
                        warningStyle);
                    GUILayout.Space(6f);
                    if (GUILayout.Button("Close", GUILayout.Height(30f)))
                    {
                        Close();
                    }
                }
                else
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(string.Format("Revert to VAB (${0:N0})", quote.TotalCharge), GUILayout.Height(32f)))
                        {
                            ExecuteRevert(EditorFacility.VAB);
                        }
                        GUILayout.Space(6f);
                        if (GUILayout.Button(string.Format("Revert to SPH (${0:N0})", quote.TotalCharge), GUILayout.Height(32f)))
                        {
                            ExecuteRevert(EditorFacility.SPH);
                        }
                    }

                    GUILayout.Space(4f);

                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Refresh", GUILayout.Width(90f), GUILayout.Height(26f)))
                        {
                            RefreshQuote();
                        }
                        if (GUILayout.Button(Localizer.Format("#autoLOC_MCE_Exit_Button_WithoutReverting"), GUILayout.Height(26f)))
                        {
                            Close();
                        }
                    }
                }
            }

            GUI.DragWindow();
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
            // Recompute right at execution time so altitude/orbit values match the moment of revert.
            RefreshQuote();
            if (!quote.CanRevert)
                return;

            pendingQuote = quote;
            hasPendingCharge = true;

            Close();
            FlightDriver.RevertToPrelaunch(facility);
        }
    }
}
