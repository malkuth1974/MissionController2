using System;
using System.Collections.Generic;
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
        private const float WindowWidth = 500f;
        private const float WindowHeight = 400f;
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
        private static Texture2D revertIconTex;
        private static bool iconSearched;
        private static Rect windowRect = new Rect(
            Math.Max(20f, (Screen.width - WindowWidth) * 0.5f),
            Math.Max(20f, (Screen.height - WindowHeight) * 0.5f),
            WindowWidth,
            WindowHeight);
        private static bool hasPendingCharge;
        private static RevertQuote pendingQuote;

        private ToolbarControl toolbarButton;
        private RevertQuote quote;
        private bool stylesInitialized;
        private bool showUiStyle;
        private string pendingTooltip = string.Empty;
        private MceUiTheme lastStyleTheme;
        private readonly List<Texture2D> ownedStyleTextures = new List<Texture2D>();
        private Texture2D dividerTexture;
        private GUIStyle windowStyle;
        private GUIStyle windowTitleBarStyle;
        private GUIStyle boxStyle;
        private GUIStyle headerBoxStyle;
        private GUIStyle tierActiveStyle;
        private GUIStyle tierIdleBoxStyle;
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
        private GUIStyle buttonStyle;
        private GUIStyle activeBtnStyle;
        private GUIStyle primaryRevertBtnStyle;
        private GUIStyle closeXBtnStyle;

        private Texture2D rollbackIcon;
        private Texture2D launchpadIcon;
        private Texture2D refreshIcon;
        private Texture2D warnIcon;

        private GUIStyle BtnStyle => buttonStyle ?? GUI.skin.button;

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

        private float windowOpenedAt;

        private void Awake()
        {
            windowOpenedAt = Time.unscaledTime;
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            DisposeStyleResources();
            MceUiThemeKit.Dispose();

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
            // Rebuild GUIStyles and procedural icons whenever the active MceUiTheme changes.
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme)
                return;

            DisposeStyleResources();
            MceUiThemeKit.Dispose();

            stylesInitialized = true;
            lastStyleTheme = theme;
            bool isAi = theme != MceUiTheme.VanillaKspUi;
            GUI.skin = HighLogic.Skin;

            Texture2D frameTex = MceUiThemeKit.MakeWindowFrameTex(ownedStyleTextures, 48);
            Texture2D headerTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.12f, 0.14f, 0.17f, 0.98f), new Color(0.24f, 0.28f, 0.34f, 1f));
            Texture2D boxTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.16f, 0.18f, 0.22f, 0.97f), new Color(0.26f, 0.30f, 0.37f, 1f));
            Texture2D tierIdleTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.13f, 0.15f, 0.19f, 0.96f), new Color(0.23f, 0.27f, 0.33f, 1f));
            Texture2D tierActiveTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.15f, 0.24f, 0.33f, 0.98f), new Color(0.32f, 0.62f, 0.86f, 1f));

            Texture2D btnNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.24f, 0.28f, 0.34f, 1f), new Color(0.35f, 0.40f, 0.48f, 1f), new Color(0.40f, 0.45f, 0.54f, 1f));
            Texture2D btnHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.31f, 0.36f, 0.44f, 1f), new Color(0.46f, 0.54f, 0.66f, 1f), new Color(0.52f, 0.60f, 0.72f, 1f));
            Texture2D btnActiveTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.16f, 0.36f, 0.52f, 1f), new Color(0.34f, 0.68f, 0.94f, 1f), new Color(0.42f, 0.76f, 0.98f, 1f));
            Texture2D ctaNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.48f, 0.30f, 0.10f, 1f), new Color(0.84f, 0.56f, 0.20f, 1f), new Color(0.92f, 0.66f, 0.28f, 1f));
            Texture2D ctaHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.60f, 0.38f, 0.14f, 1f), new Color(0.95f, 0.68f, 0.28f, 1f));
            Texture2D closeNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.52f, 0.16f, 0.16f, 1f), new Color(0.68f, 0.25f, 0.25f, 1f));
            Texture2D closeHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.68f, 0.22f, 0.22f, 1f), new Color(0.86f, 0.35f, 0.35f, 1f));

            dividerTexture = new Texture2D(1, 1);
            dividerTexture.SetPixel(0, 0, new Color(0.45f, 0.65f, 0.85f, 0.28f));
            dividerTexture.Apply();
            ownedStyleTextures.Add(dividerTexture);

            windowStyle = MceUiThemeKit.CreateWindowStyle(isAi, frameTex);
            windowTitleBarStyle = MceUiThemeKit.CreateTitleBarStyle();
            headerBoxStyle = MceUiThemeKit.CreateBoxStyle(isAi, headerTex, new RectOffset(10, 10, 8, 8));
            boxStyle = MceUiThemeKit.CreateBoxStyle(isAi, boxTex, new RectOffset(10, 10, 8, 8));
            tierIdleBoxStyle = MceUiThemeKit.CreateBoxStyle(isAi, tierIdleTex, new RectOffset(4, 4, 4, 4));
            tierActiveStyle = MceUiThemeKit.CreateBoxStyle(isAi, tierActiveTex, new RectOffset(4, 4, 4, 4));
            if (!isAi)
                tierActiveStyle.normal.background = HighLogic.Skin.button.onNormal.background;

            buttonStyle = MceUiThemeKit.CreateButtonStyle(isAi, btnNormalTex, btnHoverTex, btnActiveTex, Color.white, new RectOffset(8, 8, 3, 3), 11);
            buttonStyle.imagePosition = ImagePosition.ImageLeft;
            buttonStyle.wordWrap = false;

            activeBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, btnActiveTex, btnActiveTex, btnActiveTex, new Color(0.55f, 0.95f, 0.68f), new RectOffset(8, 8, 3, 3), 11);
            activeBtnStyle.fontStyle = FontStyle.Bold;
            if (!isAi)
            {
                activeBtnStyle.normal.textColor = new Color(0.45f, 0.95f, 0.60f);
                activeBtnStyle.hover.textColor = new Color(0.45f, 0.95f, 0.60f);
            }

            primaryRevertBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, ctaNormalTex, ctaHoverTex, ctaHoverTex, Color.white, new RectOffset(8, 8, 4, 4), 12);
            primaryRevertBtnStyle.fontStyle = FontStyle.Bold;
            primaryRevertBtnStyle.imagePosition = ImagePosition.ImageLeft;
            primaryRevertBtnStyle.wordWrap = false;
            if (!isAi)
            {
                primaryRevertBtnStyle.normal.textColor = new Color(1f, 0.86f, 0.36f);
                primaryRevertBtnStyle.hover.textColor = new Color(1f, 0.92f, 0.52f);
            }

            closeXBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, closeNormalTex, closeHoverTex, closeHoverTex, Color.white, new RectOffset(4, 4, 2, 2), 12);
            closeXBtnStyle.fontStyle = FontStyle.Bold;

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
                normal = { textColor = new Color(0.58f, 0.65f, 0.74f) }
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

            BuildProceduralIcons(theme);
        }

        private void DisposeStyleResources()
        {
            MceUiThemeKit.DisposeAll(ownedStyleTextures);
            dividerTexture = null;
            rollbackIcon = null;
            launchpadIcon = null;
            refreshIcon = null;
            warnIcon = null;
            stylesInitialized = false;
        }

        private void BuildProceduralIcons(MceUiTheme theme)
        {
            MceUiThemeKit.Palette pal = new MceUiThemeKit.Palette(theme);
            rollbackIcon = BuildRollbackIcon16(pal);
            launchpadIcon = BuildLaunchpadIcon16(pal);
            refreshIcon = BuildRefreshIcon16(pal);
            warnIcon = BuildWarnIcon16(pal);
        }

        private Texture2D BuildRollbackIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawArc(p, s, 8f, 7.5f, 4.8f, -45f, 225f, pal.Accent);
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(2.5f, 6.5f), new Vector2(6.5f, 9f), new Vector2(5.5f, 4.5f), pal.Accent);
            MceUiThemeKit.DrawDisc(p, s, 8f, 7.5f, 1.8f, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildLaunchpadIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 2, 2, 12, 2, pal.Slate);
            MceUiThemeKit.DrawRect(p, s, 6, 4, 4, 8, pal.White);
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(8f, 15f), new Vector2(5.5f, 12f), new Vector2(10.5f, 12f), pal.Primary);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildRefreshIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawArc(p, s, 7.5f, 7.5f, 4.8f, 35f, 315f, pal.Primary);
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(13f, 10f), new Vector2(9f, 11f), new Vector2(11f, 14f), pal.Primary);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildWarnIcon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(7.5f, 13.5f), new Vector2(1.5f, 2.5f), new Vector2(13.5f, 2.5f), pal.Danger);
            MceUiThemeKit.DrawRect(p, s, 7, 6, 2, 4, pal.White);
            MceUiThemeKit.DrawRect(p, s, 7, 3, 2, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            InitStyles();
            MceUiThemeKit.BeginTooltipPass(ref pendingTooltip);

            bool isAi = ContractBuilderVisuals.CurrentUiTheme != MceUiTheme.VanillaKspUi;
            string revertTitle = Localizer.Format("#autoLOC_MCE_MissionControllerRevertLabel");
            if (string.IsNullOrEmpty(revertTitle))
                revertTitle = "Mission Controller \u2014 Simulation Rollback";
            string activeTitle = showUiStyle ? "Mission Controller \u2014 UI Style" : revertTitle;

            float w = Math.Min(WindowWidth, Math.Max(420f, Screen.width - 40f));
            windowRect.width = w;
            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                showUiStyle ? (GUI.WindowFunction)DrawUiStyleView : DrawWindow,
                isAi ? string.Empty : activeTitle,
                windowStyle,
                GUILayout.Width(w));
            MceUiThemeKit.DrawFloatingTooltip(pendingTooltip, WindowId);
        }

        private void DrawUiStyleView(int id)
        {
            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope())
                {
                    using (new GUILayout.HorizontalScope(headerBoxStyle))
                    {
                        GUILayout.Label("Mission Controller \u2014 Choose UI Style", headerTitleStyle);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("<- Back to Revert", BtnStyle, GUILayout.Width(138f), GUILayout.Height(24f)))
                            showUiStyle = false;
                    }
                    MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));

                    GUILayout.Space(8f);
                    ContractBuilderVisuals.DrawUiThemeSelector(boxStyle, headerTitleStyle, subLabelStyle, activeBtnStyle);
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(windowRect, "Mission Controller \u2014 UI Style", windowTitleBarStyle, closeXBtnStyle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
            GUI.DragWindow();
        }

        private void DrawWindow(int id)
        {
            string revertTitle = Localizer.Format("#autoLOC_MCE_MissionControllerRevertLabel");
            if (string.IsNullOrEmpty(revertTitle))
                revertTitle = "Mission Controller \u2014 Simulation Rollback";

            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope())
                {
                    DrawMasthead();
                    GUILayout.Space(5f);

                    DrawTelemetryAndTierStrip();
                    GUILayout.Space(5f);

                    DrawCostLedger();
                    GUILayout.Space(6f);

                    DrawActions();
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(windowRect, revertTitle, windowTitleBarStyle, closeXBtnStyle, Close);
            MceUiThemeKit.CaptureWindowTooltip(ref pendingTooltip);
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
                    if (Event.current.type == EventType.Repaint)
                    {
                        Vector2 iconCenter = iconRect.center;
                        float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 2.8f);
                        MceUiThemeKit.DrawGlowRing(iconCenter, 40f + 3f * Mathf.Sin(Time.unscaledTime * 2.8f), new Color(0.30f, 0.85f, 1f, 0.38f * pulse));

                        Matrix4x4 prevMatrix = GUI.matrix;
                        if (icon == null || icon == rollbackIcon)
                            GUIUtility.RotateAroundPivot(-Time.unscaledTime * 36f, iconCenter);
                        else
                            GUIUtility.RotateAroundPivot(Mathf.Sin(Time.unscaledTime * 2.4f) * 6f, iconCenter);

                        if (icon != null)
                            GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
                        GUI.matrix = prevMatrix;

                        float theta = Time.unscaledTime * 2.4f;
                        Vector2 blipPos = iconCenter + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * 18.5f;
                        MceUiThemeKit.DrawGlowDot(blipPos, 6f, new Color(0.45f, 0.94f, 1f, 0.85f));
                    }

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
            MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));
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
            using (new GUILayout.VerticalScope(active ? tierActiveStyle : tierIdleBoxStyle))
            {
                GUILayout.Label(text, active ? tierHighlightStyle : tierIdleStyle);
            }
            if (active && Event.current.type == EventType.Repaint)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.4f);
                MceUiThemeKit.DrawRectBorderGlow(GUILayoutUtility.GetLastRect(), new Color(0.98f, 0.78f, 0.28f, 0.85f * pulse), 1.5f);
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
                        GUILayout.Space(3f);
                        using (new GUILayout.HorizontalScope())
                        {
                            MceUiThemeKit.DrawInlineIcon(warnIcon, 16f);
                            GUILayout.Space(5f);
                            GUILayout.Label("Warning: Revert cost exceeds your available Funds!", warningStyle);
                        }
                    }
                }
            }
        }

        private void DrawActions()
        {
            if (!quote.CanRevert && !quote.CanRevertToLaunch)
            {
                using (new GUILayout.HorizontalScope())
                {
                    MceUiThemeKit.DrawInlineIcon(warnIcon, 16f);
                    GUILayout.Space(5f);
                    GUILayout.Label(
                        "Revert is unavailable for this flight (already saved/reloaded or disabled).",
                        warningStyle);
                }
                GUILayout.Space(6f);
                if (GUILayout.Button("Close", BtnStyle, GUILayout.Height(28f)))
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
                string editorTip = quote.CanRevert
                    ? (isSph
                        ? "Roll back the simulation to the Spaceplane Hangar and deduct the quoted fee."
                        : "Roll back the simulation to the Vehicle Assembly Building and deduct the quoted fee.")
                    : "Reverting to the editor is unavailable for this flight.";
                GUIContent editorContent = rollbackIcon != null
                    ? new GUIContent(" " + editorLabel, rollbackIcon, editorTip)
                    : new GUIContent(editorLabel, editorTip);
                if (GUILayout.Button(editorContent, primaryRevertBtnStyle, GUILayout.Height(30f)))
                    ExecuteRevert(quote.LaunchFacility);

                GUILayout.Space(6f);

                GUI.enabled = quote.CanRevertToLaunch;
                string launchTip = quote.CanRevertToLaunch
                    ? (isSph
                        ? "Roll back the simulation to the Runway and deduct the quoted fee."
                        : "Roll back the simulation to the Launchpad and deduct the quoted fee.")
                    : "Reverting to launch is unavailable for this flight.";
                GUIContent launchContent = launchpadIcon != null
                    ? new GUIContent(" " + launchLabel, launchpadIcon, launchTip)
                    : new GUIContent(launchLabel, launchTip);
                if (GUILayout.Button(launchContent, primaryRevertBtnStyle, GUILayout.Height(30f)))
                    ExecuteRevertToLaunch();
                GUI.enabled = true;
            }

            GUILayout.Space(5f);

            using (new GUILayout.HorizontalScope())
            {
                string refreshTip = "Recalculate the rollback quote using your vessel's current altitude, speed, and flight situation.";
                GUIContent refContent = refreshIcon != null
                    ? new GUIContent(" Refresh Quote", refreshIcon, refreshTip)
                    : new GUIContent("Refresh Quote", refreshTip);
                if (GUILayout.Button(refContent, BtnStyle, GUILayout.Width(122f), GUILayout.Height(26f)))
                    RefreshQuote();

                GUILayout.Space(4f);
                if (GUILayout.Button(new GUIContent("UI Style...", "Switch between Modern Dark and Classic KSP window themes."), BtnStyle, GUILayout.Width(88f), GUILayout.Height(26f)))
                    showUiStyle = true;

                GUILayout.Space(4f);
                if (GUILayout.Button(new GUIContent(Localizer.Format("#autoLOC_MCE_Exit_Button_WithoutReverting"), "Close this window and continue the current flight without reverting."), BtnStyle, GUILayout.Height(26f)))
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
