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
        private const float WindowWidth = 768f;
        private const float CardWidth = 356f;
        private const int WindowId = 48291739;

        private static ContractBidWindow instance;
        private static Game cachedBidGame;
        private static readonly Dictionary<string, CachedBidSet> DailyBidCache = new Dictionary<string, CachedBidSet>();
        private sealed class CachedBidSet
        {
            public int Day;
            public List<CustomContractBid> Bids;
        }
        private static Texture2D windowBgTex;
        private static Texture2D cardBgTex;
        private static Texture2D logoFrameTex;
        private static Rect windowRect = new Rect(
            Math.Max(20f, (Screen.width - WindowWidth) * 0.5f),
            Math.Max(20f, (Screen.height - 600f) * 0.5f),
            WindowWidth,
            600f);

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
        private GUIStyle windowStyle;
        private GUIStyle cardStyle;
        private GUIStyle logoFrameStyle;
        private GUIStyle headerStyle;
        private GUIStyle agencyTitleStyle;
        private GUIStyle pitchStyle;
        private GUIStyle statLabelStyle;
        private GUIStyle fundsValueStyle;
        private GUIStyle penaltyValueStyle;
        private GUIStyle scienceValueStyle;
        private GUIStyle repValueStyle;
        private GUIStyle prestigeStyle;
        private GUIStyle statusOkStyle;
        private GUIStyle statusErrStyle;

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
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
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
                : string.Format("{0} agency offers received — compare terms and choose one to send to Mission Control.", bids.Count);
            isErrorStatus = !string.IsNullOrEmpty(error) || bids.Count == 0;
        }

        private void InitStyles()
        {
            // Bug fix — Lesson learned: Cache the active MceUiTheme alongside stylesInitialized and rebuild styles/skin when the theme changes, matching the other MCE windows.
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInitialized && theme == lastStyleTheme)
                return;

            stylesInitialized = true;
            lastStyleTheme = theme;
            GUI.skin = theme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            if (windowBgTex == null)
            {
                windowBgTex = new Texture2D(1, 1);
                windowBgTex.SetPixel(0, 0, new Color(0.10f, 0.12f, 0.16f, 0.98f));
                windowBgTex.Apply();
            }

            if (cardBgTex == null)
            {
                cardBgTex = new Texture2D(1, 1);
                cardBgTex.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.11f, 0.94f));
                cardBgTex.Apply();
            }

            if (logoFrameTex == null)
            {
                logoFrameTex = new Texture2D(1, 1);
                logoFrameTex.SetPixel(0, 0, new Color(0.92f, 0.94f, 0.97f, 0.95f));
                logoFrameTex.Apply();
            }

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

            cardStyle = new GUIStyle(GUI.skin.box);
            if (theme == MceUiTheme.AiCodedUi)
                cardStyle.normal.background = cardBgTex;
            cardStyle.padding = new RectOffset(10, 10, 8, 8);

            logoFrameStyle = new GUIStyle(GUI.skin.box);
            logoFrameStyle.normal.background = logoFrameTex;
            logoFrameStyle.padding = new RectOffset(2, 2, 2, 2);

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                wordWrap = true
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
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.92f, 0.55f) }
            };

            penaltyValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.52f, 0.44f) }
            };

            scienceValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.42f, 0.86f, 1f) }
            };

            repValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.84f, 0.35f) }
            };

            prestigeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };

            statusOkStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.65f, 0.90f, 1f) }
            };

            statusErrStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.48f, 0.38f) }
            };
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
            InitStyles();
            GUI.skin = ContractBuilderVisuals.CurrentUiTheme == MceUiTheme.MalkuthOldCrappyUi ? null : HighLogic.Skin;

            string title = "Sponsor Bids — " + GetDisplayContractTitle();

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
                DrawHeader();
                GUILayout.Space(6f);

                scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.Height(424f));
                DrawBidGrid();
                GUILayout.EndScrollView();

                GUILayout.Space(6f);
                DrawFooter();
            }

            GUI.DragWindow();
        }

        private void DrawHeader()
        {
            using (new GUILayout.VerticalScope(cardStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    string bodyText = targetBody != null ? targetBody.bodyName : "Target Body";
                    GUILayout.Label(
                        string.Format("{0} ({1} — {2} offers)", GetDisplayContractTitle(), bodyText, bids.Count),
                        headerStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label("Offers valid today", pitchStyle);
                }

                if (!string.IsNullOrEmpty(missionSummary))
                {
                    GUILayout.Space(2f);
                    GUILayout.Label(missionSummary, pitchStyle);
                }
            }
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

            for (int i = 0; i < bids.Count; i += 2)
            {
                using (new GUILayout.HorizontalScope())
                {
                    DrawBidCard(bids[i]);
                    if (i + 1 < bids.Count)
                    {
                        GUILayout.Space(8f);
                        DrawBidCard(bids[i + 1]);
                    }
                    else
                    {
                        GUILayout.FlexibleSpace();
                    }
                }
                GUILayout.Space(6f);
            }
        }

        private void DrawBidCard(CustomContractBid bid)
        {
            using (new GUILayout.VerticalScope(cardStyle, GUILayout.Width(CardWidth), GUILayout.Height(198f)))
            {
                DrawAgencyHeader(bid);
                GUILayout.Space(4f);
                GUILayout.Label(bid.Pitch, pitchStyle, GUILayout.Height(36f));
                GUILayout.Space(4f);
                DrawRewardsBlock(bid);
                GUILayout.FlexibleSpace();
                DrawCardActions(bid);
            }
        }

        private void DrawAgencyHeader(CustomContractBid bid)
        {
            Texture logoTex = bid.SponsorAgent != null
                ? (Texture)(bid.SponsorAgent.LogoScaled != null ? bid.SponsorAgent.LogoScaled : bid.SponsorAgent.Logo)
                : null;

            string agencyName = bid.SponsorAgent != null
                ? (!string.IsNullOrEmpty(bid.SponsorAgent.Title) ? bid.SponsorAgent.Title : bid.SponsorAgent.Name)
                : "Independent Sponsor";

            using (new GUILayout.HorizontalScope())
            {
                using (new GUILayout.VerticalScope(logoFrameStyle, GUILayout.Width(68f), GUILayout.Height(44f)))
                {
                    Rect slot = GUILayoutUtility.GetRect(62f, 38f);
                    if (logoTex != null)
                        GUI.DrawTexture(slot, logoTex, ScaleMode.ScaleToFit);
                    else
                        GUI.Label(slot, "NO LOGO", statLabelStyle);
                }

                GUILayout.Space(6f);

                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Label(agencyName, agencyTitleStyle);
                    using (new GUILayout.HorizontalScope())
                    {
                        prestigeStyle.normal.textColor = GetArchetypeColor(bid.Archetype);
                        GUILayout.Label(bid.CategoryLabel, prestigeStyle);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(FormatPrestige(bid.Contract), statLabelStyle);
                    }
                }
            }
        }

        private void DrawRewardsBlock(CustomContractBid bid)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(string.Format("Advance: +${0:N0}", bid.TotalAdvance), fundsValueStyle, GUILayout.Width(160f));
                GUILayout.Label(string.Format("Failure: -${0:N0}", bid.TotalFailure), penaltyValueStyle);
            }

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(string.Format("Complete: +${0:N0}", bid.TotalCompletion), fundsValueStyle, GUILayout.Width(160f));
                string deadlineText = bid.DeadlineDays >= 100000
                    ? "Long-term"
                    : string.Format("{0:N0} days", bid.DeadlineDays);
                GUILayout.Label("Deadline: " + deadlineText, statLabelStyle);
            }

            using (new GUILayout.HorizontalScope())
            {
                GUIStyle sciStyle = bid.TotalScience > 0f ? scienceValueStyle : statLabelStyle;
                GUILayout.Label(string.Format("Science: +{0:0.#} Sci", bid.TotalScience), sciStyle, GUILayout.Width(160f));
                GUILayout.Label(string.Format("Rep: +{0:0.#}", bid.TotalReputation), repValueStyle);
            }
        }

        private void DrawCardActions(CustomContractBid bid)
        {
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Send as Offer (MC)", GUILayout.Height(28f)))
                    CommitBid(bid, false);

                GUILayout.Space(4f);

                if (GUILayout.Button("Accept to Active", GUILayout.Width(148f), GUILayout.Height(28f)))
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
                if (GUILayout.Button("<- Back to Builder", GUILayout.Width(135f), GUILayout.Height(28f)))
                    Close();
            }
        }

        private static Color GetArchetypeColor(BidArchetype archetype)
        {
            switch (archetype)
            {
                case BidArchetype.CommercialFunds:
                    return new Color(0.45f, 0.95f, 0.55f);
                case BidArchetype.ScienceGrant:
                    return new Color(0.45f, 0.88f, 1f);
                case BidArchetype.PrestigeShowcase:
                    return new Color(1f, 0.85f, 0.35f);
                default:
                    return new Color(0.84f, 0.88f, 0.96f);
            }
        }

        private static string FormatPrestige(Contract c)
        {
            if (c == null)
                return string.Empty;

            switch (c.Prestige)
            {
                case Contract.ContractPrestige.Trivial:
                    return "★ Trivial";
                case Contract.ContractPrestige.Significant:
                    return "★★ Significant";
                case Contract.ContractPrestige.Exceptional:
                    return "★★★ Exceptional";
                default:
                    return string.Empty;
            }
        }
    }
}
