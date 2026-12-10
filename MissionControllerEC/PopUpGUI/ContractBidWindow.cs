using System;
using System.Collections.Generic;
using ClickThroughFix;
using Contracts;
using MissionControllerEC.MCEContracts;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Displays randomized competing Sponsor Agency offers for a custom mission before
    /// the player commits the contract to Mission Control or accepts it directly.
    /// </summary>
    internal class ContractBidWindow : MonoBehaviour
    {
        private const float WindowWidth = 840f;
        private const float WindowHeight = 640f;
        private const int WindowId = 48291739;

        private static float EffectiveWidth => Math.Min(WindowWidth, Math.Max(680f, Screen.width - 40f));
        private static float EffectiveHeight => Math.Min(WindowHeight, Math.Max(520f, Screen.height - 40f));

        private static ContractBidWindow instance;
        private static Game cachedBidGame;
        private static readonly Dictionary<string, CachedBidSet> DailyBidCache = new Dictionary<string, CachedBidSet>();
        private sealed class CachedBidSet
        {
            public int Day;
            public List<CustomContractBid> Bids;
        }

        private static Rect windowRect = new Rect(
            Math.Max(20f, (Screen.width - WindowWidth) * 0.5f),
            Math.Max(20f, (Screen.height - WindowHeight) * 0.5f),
            WindowWidth,
            WindowHeight);

        private CustomContractDefinition definition;
        private CelestialBody targetBody;
        private string missionTitle;
        private string missionSummary;
        private readonly List<CustomContractBid> bids = new List<CustomContractBid>();
        private Action<string> onBidCommitted;
        private string statusMessage = string.Empty;
        private bool isErrorStatus;
        private Vector2 scrollPos;

        private bool stylesInitialized;
        private MceUiTheme lastStyleTheme;
        private readonly List<Texture2D> ownedStyleTextures = new List<Texture2D>();
        private GUIStyle windowStyle;
        private GUIStyle windowTitleBarStyle;
        private GUIStyle headerBoxStyle;
        private GUIStyle cardStyle;
        private GUIStyle rewardsSubBoxStyle;
        private GUIStyle logoFrameStyle;
        private GUIStyle headerStyle;
        private GUIStyle agencyTitleStyle;
        private GUIStyle pitchStyle;
        private GUIStyle statLabelStyle;
        private GUIStyle fundsValueStyle;
        private GUIStyle penaltyValueStyle;
        private GUIStyle scienceValueStyle;
        private GUIStyle repValueStyle;
        private GUIStyle statusOkStyle;
        private GUIStyle statusErrStyle;
        private GUIStyle buttonStyle;
        private GUIStyle primaryAcceptBtnStyle;
        private GUIStyle closeXBtnStyle;
        private GUIStyle pillGreenStyle;
        private GUIStyle pillCyanStyle;
        private GUIStyle pillGoldStyle;
        private GUIStyle pillSlateStyle;

        private Texture2D mastheadIcon;
        private Texture2D fundsIcon;
        private Texture2D penaltyIcon;
        private Texture2D scienceIcon;
        private Texture2D repIcon;
        private Texture2D offerIcon;
        private Texture2D acceptIcon;

        private float windowOpenedAt;

        private GUIStyle BtnStyle => buttonStyle ?? GUI.skin.button;

        internal static bool IsOpen => instance != null;

        internal static void Open(
            CustomContractDefinition definition,
            CelestialBody targetBody,
            string missionTitle,
            string missionSummary,
            Action<string> onBidCommitted)
        {
            if (HighLogic.LoadedScene != GameScenes.SPACECENTER)
                return;

            if (instance == null)
            {
                GameObject host = new GameObject("MCE_ContractBidWindow");
                instance = host.AddComponent<ContractBidWindow>();
            }

            instance.definition = definition;
            instance.targetBody = targetBody;
            instance.missionTitle = missionTitle != null ? missionTitle.Trim() : string.Empty;
            instance.missionSummary = missionSummary ?? string.Empty;
            instance.onBidCommitted = onBidCommitted;
            instance.windowOpenedAt = Time.unscaledTime;
            instance.RerollBids();
        }

        internal static void Close()
        {
            if (instance == null)
                return;

            ContractBidWindow closing = instance;
            instance = null;
            Destroy(closing.gameObject);
        }

        private void Awake()
        {
            windowOpenedAt = Time.unscaledTime;
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            DisposeStyleResources();
            if (instance == this)
                instance = null;
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            Close();
        }

        // MC3-REVIEW: Cache sponsor bids per mission & KSP day so closing/reopening cannot reroll offers.
        private static int GetCurrentKspDay()
        {
            double daySec = KSPUtil.dateTimeFormatter != null && KSPUtil.dateTimeFormatter.Day > 0
                ? KSPUtil.dateTimeFormatter.Day
                : 21600.0;
            return (int)Math.Floor(Planetarium.GetUniversalTime() / daySec);
        }

        private string GetCacheKey()
        {
            string defId = definition != null ? definition.Id : "";
            int bodyId = targetBody != null ? targetBody.flightGlobalsIndex : -1;
            return string.Format("{0}|{1}|{2}|{3}", defId, bodyId, missionTitle ?? "", missionSummary ?? "");
        }

        private void RerollBids()
        {
            if (cachedBidGame != HighLogic.CurrentGame)
            {
                DailyBidCache.Clear();
                cachedBidGame = HighLogic.CurrentGame;
            }

            bids.Clear();
            string key = GetCacheKey();
            int today = GetCurrentKspDay();
            string error = null;

            CachedBidSet cached;
            if (DailyBidCache.TryGetValue(key, out cached) && cached != null && cached.Day == today && cached.Bids != null && cached.Bids.Count > 0)
            {
                bids.AddRange(cached.Bids);
            }
            else
            {
                List<CustomContractBid> generated = CustomContractBidService.GenerateBids(definition, targetBody, out error);
                if (generated != null && generated.Count > 0)
                {
                    bids.AddRange(generated);
                    DailyBidCache[key] = new CachedBidSet { Day = today, Bids = new List<CustomContractBid>(generated) };
                }
            }

            statusMessage = !string.IsNullOrEmpty(error)
                ? error
                : string.Format("{0} agency offers received \u2014 compare terms and choose one to send to Mission Control.", bids.Count);
            isErrorStatus = !string.IsNullOrEmpty(error) || bids.Count == 0;
        }

        private void InitStyles()
        {
            // Bug fix — Lesson learned: Cache the active MceUiTheme alongside stylesInitialized and rebuild styles/skin when the theme changes.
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
            Texture2D cardTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.16f, 0.18f, 0.22f, 0.97f), new Color(0.26f, 0.30f, 0.37f, 1f));
            Texture2D subBoxTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.12f, 0.14f, 0.18f, 0.96f), new Color(0.22f, 0.26f, 0.33f, 1f));
            Texture2D logoFrameTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.92f, 0.94f, 0.97f, 0.96f), new Color(0.45f, 0.52f, 0.62f, 1f));

            Texture2D btnNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.24f, 0.28f, 0.34f, 1f), new Color(0.35f, 0.40f, 0.48f, 1f), new Color(0.40f, 0.45f, 0.54f, 1f));
            Texture2D btnHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.31f, 0.36f, 0.44f, 1f), new Color(0.46f, 0.54f, 0.66f, 1f), new Color(0.52f, 0.60f, 0.72f, 1f));
            Texture2D btnActiveTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.16f, 0.36f, 0.52f, 1f), new Color(0.34f, 0.68f, 0.94f, 1f), new Color(0.42f, 0.76f, 0.98f, 1f));
            Texture2D ctaNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.16f, 0.45f, 0.27f, 1f), new Color(0.30f, 0.72f, 0.44f, 1f), new Color(0.38f, 0.82f, 0.52f, 1f));
            Texture2D ctaHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.21f, 0.55f, 0.33f, 1f), new Color(0.40f, 0.86f, 0.56f, 1f));
            Texture2D closeNormalTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.52f, 0.16f, 0.16f, 1f), new Color(0.68f, 0.25f, 0.25f, 1f));
            Texture2D closeHoverTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.68f, 0.22f, 0.22f, 1f), new Color(0.86f, 0.35f, 0.35f, 1f));

            Texture2D pillGreenTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.14f, 0.40f, 0.23f, 0.96f), new Color(0.32f, 0.74f, 0.45f, 1f));
            Texture2D pillCyanTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.14f, 0.33f, 0.50f, 0.96f), new Color(0.32f, 0.70f, 0.94f, 1f));
            Texture2D pillGoldTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.45f, 0.33f, 0.11f, 0.96f), new Color(0.84f, 0.62f, 0.22f, 1f));
            Texture2D pillSlateTex = MceUiThemeKit.MakeBorderedTex(ownedStyleTextures, 12, new Color(0.22f, 0.26f, 0.33f, 0.96f), new Color(0.36f, 0.42f, 0.52f, 1f));

            windowStyle = MceUiThemeKit.CreateWindowStyle(isAi, frameTex);
            windowTitleBarStyle = MceUiThemeKit.CreateTitleBarStyle();
            headerBoxStyle = MceUiThemeKit.CreateBoxStyle(isAi, headerTex, new RectOffset(10, 10, 7, 7));
            cardStyle = MceUiThemeKit.CreateBoxStyle(isAi, cardTex, new RectOffset(10, 10, 8, 8));
            rewardsSubBoxStyle = MceUiThemeKit.CreateBoxStyle(isAi, subBoxTex, new RectOffset(8, 8, 6, 6));
            logoFrameStyle = MceUiThemeKit.CreateBoxStyle(true, logoFrameTex, new RectOffset(2, 2, 2, 2));

            buttonStyle = MceUiThemeKit.CreateButtonStyle(isAi, btnNormalTex, btnHoverTex, btnActiveTex, Color.white, new RectOffset(8, 8, 3, 3), 11);
            buttonStyle.imagePosition = ImagePosition.ImageLeft;
            buttonStyle.wordWrap = false;

            primaryAcceptBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, ctaNormalTex, ctaHoverTex, ctaHoverTex, Color.white, new RectOffset(8, 8, 3, 3), 11);
            primaryAcceptBtnStyle.fontStyle = FontStyle.Bold;
            primaryAcceptBtnStyle.imagePosition = ImagePosition.ImageLeft;
            primaryAcceptBtnStyle.wordWrap = false;
            if (!isAi)
            {
                primaryAcceptBtnStyle.normal.textColor = new Color(0.50f, 0.98f, 0.62f);
                primaryAcceptBtnStyle.hover.textColor = new Color(0.65f, 1f, 0.75f);
            }

            closeXBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, closeNormalTex, closeHoverTex, closeHoverTex, Color.white, new RectOffset(4, 4, 2, 2), 12);
            closeXBtnStyle.fontStyle = FontStyle.Bold;

            pillGreenStyle = MceUiThemeKit.CreatePillStyle(pillGreenTex, new Color(0.86f, 1f, 0.90f));
            pillCyanStyle = MceUiThemeKit.CreatePillStyle(pillCyanTex, new Color(0.86f, 0.95f, 1f));
            pillGoldStyle = MceUiThemeKit.CreatePillStyle(pillGoldTex, new Color(1f, 0.92f, 0.74f));
            pillSlateStyle = MceUiThemeKit.CreatePillStyle(pillSlateTex, new Color(0.88f, 0.92f, 0.97f));

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.78f, 0.34f) }
            };

            agencyTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            pitchStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.80f, 0.85f, 0.92f) }
            };

            statLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.75f, 0.80f, 0.86f) }
            };

            fundsValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.92f, 0.55f) }
            };

            penaltyValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.52f, 0.44f) }
            };

            scienceValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.42f, 0.86f, 1f) }
            };

            repValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.84f, 0.35f) }
            };

            statusOkStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.65f, 0.90f, 1f) }
            };

            statusErrStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.48f, 0.38f) }
            };

            BuildProceduralIcons(theme);
        }

        private void DisposeStyleResources()
        {
            MceUiThemeKit.DisposeAll(ownedStyleTextures);
            mastheadIcon = null;
            fundsIcon = null;
            penaltyIcon = null;
            scienceIcon = null;
            repIcon = null;
            offerIcon = null;
            acceptIcon = null;
            stylesInitialized = false;
        }

        private void BuildProceduralIcons(MceUiTheme theme)
        {
            MceUiThemeKit.Palette pal = new MceUiThemeKit.Palette(theme);
            mastheadIcon = BuildBriefcase18(pal);
            fundsIcon = BuildPlus16(pal);
            penaltyIcon = BuildPenalty16(pal);
            scienceIcon = BuildAtom16(pal);
            repIcon = BuildStar16(pal);
            offerIcon = BuildOffer16(pal);
            acceptIcon = BuildCheck16(pal);
        }

        private Texture2D BuildBriefcase18(MceUiThemeKit.Palette pal)
        {
            const int s = 18;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 6, 13, 6, 2, pal.Secondary);
            MceUiThemeKit.DrawRect(p, s, 3, 3, 12, 10, pal.Primary);
            MceUiThemeKit.DrawRect(p, s, 3, 8, 12, 2, pal.Accent);
            MceUiThemeKit.DrawRect(p, s, 8, 7, 2, 3, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildPlus16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.0f, pal.Success);
            MceUiThemeKit.DrawRect(p, s, 7, 4, 2, 8, pal.White);
            MceUiThemeKit.DrawRect(p, s, 4, 7, 8, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildPenalty16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.0f, pal.Danger);
            MceUiThemeKit.DrawRect(p, s, 4, 7, 8, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildAtom16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawCircleRing(p, s, 7.5f, 7.5f, 5.2f, 0.8f, pal.Primary);
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 2.2f, pal.Accent);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildStar16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(7.5f, 14f), new Vector2(2.5f, 4.5f), new Vector2(12.5f, 4.5f), pal.Accent);
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(7.5f, 1.5f), new Vector2(2.5f, 11f), new Vector2(12.5f, 11f), pal.Accent);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildOffer16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 2, 3, 12, 10, pal.Secondary);
            MceUiThemeKit.DrawLine(p, s, 2, 12, 7, 7, pal.Primary, 1);
            MceUiThemeKit.DrawLine(p, s, 13, 12, 8, 7, pal.Primary, 1);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private Texture2D BuildCheck16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.0f, pal.Success);
            MceUiThemeKit.DrawLine(p, s, 4, 7, 7, 4, pal.White, 2);
            MceUiThemeKit.DrawLine(p, s, 7, 4, 12, 11, pal.White, 2);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedStyleTextures);
        }

        private string GetDisplayContractTitle()
        {
            if (!string.IsNullOrEmpty(missionTitle))
                return missionTitle;
            if (bids.Count > 0 && bids[0].Contract != null && !string.IsNullOrEmpty(bids[0].Contract.Title))
                return bids[0].Contract.Title;
            if (definition != null && !string.IsNullOrEmpty(definition.DisplayTitle))
                return definition.DisplayTitle;
            return "Sponsor Contract Bids";
        }

        private void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            InitStyles();

            bool isAi = ContractBuilderVisuals.CurrentUiTheme != MceUiTheme.VanillaKspUi;
            string title = "Sponsor Bids \u2014 " + GetDisplayContractTitle();

            float w = EffectiveWidth;
            float h = EffectiveHeight;
            windowRect.width = w;
            windowRect.height = h;
            windowRect.x = Mathf.Clamp(windowRect.x, 10f, Math.Max(10f, Screen.width - w - 10f));
            windowRect.y = Mathf.Clamp(windowRect.y, 10f, Math.Max(10f, Screen.height - h - 10f));

            windowRect = ClickThruBlocker.GUILayoutWindow(
                WindowId,
                windowRect,
                DrawWindow,
                isAi ? string.Empty : title,
                windowStyle,
                GUILayout.Width(w),
                GUILayout.Height(h));
        }

        private void DrawWindow(int id)
        {
            string title = "Sponsor Bids \u2014 " + GetDisplayContractTitle();

            Color prevFadeColor = MceUiThemeKit.BeginWindowFadeIn(windowOpenedAt);
            try
            {
                using (new GUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
                {
                    DrawHeader();
                    GUILayout.Space(6f);

                    scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));
                    DrawBidGrid();
                    GUILayout.EndScrollView();

                    GUILayout.Space(6f);
                    DrawFooter();
                }
            }
            finally
            {
                GUI.color = prevFadeColor;
            }

            MceUiThemeKit.DrawTitleBarOverlay(windowRect, title, windowTitleBarStyle, closeXBtnStyle, Close);
            GUI.DragWindow();
        }

        private void DrawHeader()
        {
            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    MceUiThemeKit.DrawInlineIcon(mastheadIcon, 20f);
                    GUILayout.Space(8f);
                    string bodyText = targetBody != null ? targetBody.bodyName : "Target Body";
                    GUILayout.Label(
                        string.Format("{0} ({1} \u2014 {2} offers)", GetDisplayContractTitle(), bodyText, bids.Count),
                        headerStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label("Valid Today", pillCyanStyle, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
                }

                if (!string.IsNullOrEmpty(missionSummary))
                {
                    GUILayout.Space(3f);
                    GUILayout.Label(missionSummary, pitchStyle);
                }
            }
            MceUiThemeKit.DrawMastheadScanline(GUILayoutUtility.GetLastRect(), new Color(0.32f, 0.86f, 1f));
        }

        private void DrawBidGrid()
        {
            if (bids.Count == 0)
            {
                using (new GUILayout.VerticalScope(cardStyle))
                {
                    GUILayout.Label("No sponsor offers are currently available.", statusErrStyle);
                }
                return;
            }

            int bestIdx = -1;
            double bestScore = -1.0;
            for (int i = 0; i < bids.Count; i++)
            {
                CustomContractBid candidate = bids[i];
                if (candidate == null)
                    continue;
                double score = candidate.TotalAdvance + candidate.TotalCompletion + candidate.TotalScience * 1000.0;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            float cardWidth = Math.Max(310f, (windowRect.width - 46f) * 0.5f);
            for (int i = 0; i < bids.Count; i += 2)
            {
                using (new GUILayout.HorizontalScope())
                {
                    DrawBidCard(bids[i], cardWidth, i == bestIdx);
                    if (i + 1 < bids.Count)
                    {
                        GUILayout.Space(8f);
                        DrawBidCard(bids[i + 1], cardWidth, (i + 1) == bestIdx);
                    }
                    else
                    {
                        GUILayout.FlexibleSpace();
                    }
                }
                GUILayout.Space(6f);
            }
        }

        private void DrawBidCard(CustomContractBid bid, float cardWidth, bool isBest)
        {
            using (new GUILayout.VerticalScope(cardStyle, GUILayout.Width(cardWidth), GUILayout.Height(214f)))
            {
                DrawAgencyHeader(bid, isBest);
                GUILayout.Space(4f);
                GUILayout.Label(bid.Pitch, pitchStyle, GUILayout.Height(36f));
                GUILayout.Space(4f);
                DrawRewardsBlock(bid);
                GUILayout.FlexibleSpace();
                DrawCardActions(bid);
            }

            if (isBest && Event.current.type == EventType.Repaint)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.0f);
                MceUiThemeKit.DrawRectBorderGlow(GUILayoutUtility.GetLastRect(), new Color(0.98f, 0.78f, 0.28f, pulse), 1.5f);
            }
        }

        private void DrawAgencyHeader(CustomContractBid bid, bool isBest)
        {
            Texture logoTex = bid.SponsorAgent != null
                ? (Texture)(bid.SponsorAgent.LogoScaled != null ? bid.SponsorAgent.LogoScaled : bid.SponsorAgent.Logo)
                : null;

            string agencyName = bid.SponsorAgent != null
                ? (!string.IsNullOrEmpty(bid.SponsorAgent.Title) ? bid.SponsorAgent.Title : bid.SponsorAgent.Name)
                : "Independent Sponsor";

            using (new GUILayout.HorizontalScope())
            {
                using (new GUILayout.VerticalScope(logoFrameStyle, GUILayout.Width(66f), GUILayout.Height(42f)))
                {
                    Rect slot = GUILayoutUtility.GetRect(60f, 36f);
                    if (logoTex != null)
                        GUI.DrawTexture(slot, logoTex, ScaleMode.ScaleToFit);
                    else
                        GUI.Label(slot, "NO LOGO", statLabelStyle);
                }

                GUILayout.Space(8f);

                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Label(agencyName, agencyTitleStyle);
                    GUILayout.Space(2f);
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label(bid.CategoryLabel, GetArchetypePillStyle(bid.Archetype), GUILayout.ExpandWidth(false), GUILayout.Height(19f));
                        if (isBest)
                        {
                            GUILayout.Space(4f);
                            Color savedColor = GUI.color;
                            float pillPulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 3.2f);
                            GUI.color = new Color(savedColor.r, savedColor.g, savedColor.b, savedColor.a * pillPulse);
                            GUILayout.Label("TOP OFFER", pillGoldStyle, GUILayout.ExpandWidth(false), GUILayout.Height(19f));
                            GUI.color = savedColor;
                        }
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(FormatPrestige(bid.Contract), statLabelStyle);
                    }
                }
            }
        }

        private void DrawRewardsBlock(CustomContractBid bid)
        {
            using (new GUILayout.VerticalScope(rewardsSubBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    MceUiThemeKit.DrawInlineIcon(fundsIcon, 14f);
                    GUILayout.Space(4f);
                    GUILayout.Label(string.Format("Advance: +${0:N0}", bid.TotalAdvance), fundsValueStyle, GUILayout.Width(155f));
                    MceUiThemeKit.DrawInlineIcon(penaltyIcon, 14f);
                    GUILayout.Space(4f);
                    GUILayout.Label(string.Format("Failure: -${0:N0}", bid.TotalFailure), penaltyValueStyle);
                }

                GUILayout.Space(2f);
                using (new GUILayout.HorizontalScope())
                {
                    MceUiThemeKit.DrawInlineIcon(fundsIcon, 14f);
                    GUILayout.Space(4f);
                    GUILayout.Label(string.Format("Complete: +${0:N0}", bid.TotalCompletion), fundsValueStyle, GUILayout.Width(155f));
                    string deadlineText = bid.DeadlineDays >= 100000
                        ? "Long-term"
                        : string.Format("{0:N0} days", bid.DeadlineDays);
                    GUILayout.Label("Deadline: " + deadlineText, statLabelStyle);
                }

                GUILayout.Space(2f);
                using (new GUILayout.HorizontalScope())
                {
                    MceUiThemeKit.DrawInlineIcon(scienceIcon, 14f);
                    GUILayout.Space(4f);
                    GUIStyle sciStyle = bid.TotalScience > 0f ? scienceValueStyle : statLabelStyle;
                    GUILayout.Label(string.Format("Science: +{0:0.#} Sci", bid.TotalScience), sciStyle, GUILayout.Width(155f));
                    MceUiThemeKit.DrawInlineIcon(repIcon, 14f);
                    GUILayout.Space(4f);
                    GUILayout.Label(string.Format("Rep: +{0:0.#}", bid.TotalReputation), repValueStyle);
                }
            }
        }

        private void DrawCardActions(CustomContractBid bid)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUIContent offerContent = offerIcon != null ? new GUIContent(" Send as Offer (MC)", offerIcon) : new GUIContent("Send as Offer (MC)");
                if (GUILayout.Button(offerContent, BtnStyle, GUILayout.Height(28f)))
                    CommitBid(bid, false);

                GUILayout.Space(6f);

                GUIContent acceptContent = acceptIcon != null ? new GUIContent(" Accept to Active", acceptIcon) : new GUIContent("Accept to Active");
                if (GUILayout.Button(acceptContent, primaryAcceptBtnStyle, GUILayout.Width(158f), GUILayout.Height(28f)))
                    CommitBid(bid, true);
            }
        }

        private void CommitBid(CustomContractBid bid, bool acceptImmediately)
        {
            string msg;
            bool ok = CustomContractBidService.SendToMissionControl(definition, bid, acceptImmediately, out msg);
            if (!ok)
            {
                statusMessage = msg;
                isErrorStatus = true;
                return;
            }

            DailyBidCache.Remove(GetCacheKey());
            onBidCommitted?.Invoke(msg);
            Close();
        }

        private void DrawFooter()
        {
            if (!string.IsNullOrEmpty(statusMessage))
                GUILayout.Label(statusMessage, isErrorStatus ? statusErrStyle : statusOkStyle);

            GUILayout.Space(4f);

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Send as Offer = Mission Control Available tab  |  Accept to Active = Active Contracts now.", statLabelStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("<- Back to Builder", BtnStyle, GUILayout.Width(142f), GUILayout.Height(26f)))
                    Close();
            }
        }

        private GUIStyle GetArchetypePillStyle(BidArchetype archetype)
        {
            switch (archetype)
            {
                case BidArchetype.CommercialFunds:
                    return pillGreenStyle;
                case BidArchetype.ScienceGrant:
                    return pillCyanStyle;
                case BidArchetype.PrestigeShowcase:
                    return pillGoldStyle;
                default:
                    return pillSlateStyle;
            }
        }

        private static string FormatPrestige(Contract c)
        {
            if (c == null)
                return string.Empty;

            switch (c.Prestige)
            {
                case Contract.ContractPrestige.Trivial:
                    return "\u2605 Trivial";
                case Contract.ContractPrestige.Significant:
                    return "\u2605\u2605 Significant";
                case Contract.ContractPrestige.Exceptional:
                    return "\u2605\u2605\u2605 Exceptional";
                default:
                    return string.Empty;
            }
        }
    }
}
