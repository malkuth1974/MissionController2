using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Shared Career Finance &amp; Stage Recovery Ledger renderer used by both
    /// <see cref="StageRecoveryEditorWindow"/> (VAB/SPH) and <see cref="ContractBuilderWindow"/>
    /// (Space Center Custom Mission Dossier &amp; standalone Finance Ledger window).
    /// </summary>
    internal sealed class RecoveryHistoryUI
    {
        internal enum FilterMode
        {
            Launches = 0,
            All = 1,
            Recovered = 2,
            Powered = 3,
            Parachute = 4,
            Lost = 5
        }

        private struct PillDescriptor
        {
            public string Label;
            public Texture2D Icon;
            public float Width;
            public bool Selected;
            public Action OnClick;
        }

        private struct KpiSnapshot
        {
            public double Credits;
            public string CreditsSub;
            public double Debits;
            public string DebitsSub;
            public double Net;
            public string NetSub;
            public int Count;
            public string CountSub;
        }

        private const string UnifiedAllTabId = "__unified_all__";
        private const string MissionPayoutsTabId = "__mission_payouts__";
        private const string ExternalAllTabId = "__external_all__";

        private FilterMode filter = FilterMode.Launches;
        private string activeCustomTabId;
        private int expandedIndex = -1;
        private int expandedLaunchIndex = -1;
        private bool confirmClear;
        private float confirmClearExpire;
#if MC3_DEV
        private string devImportStatus;
        private float devImportStatusExpire;
#endif
        private Vector2 scrollPos;
        private Vector2 customPillScrollPos;

        private bool stylesInit;
        private MceUiTheme lastTheme;
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();

        private GUIStyle boxStyle, kpiCardStyle, rowStyle, launchRowStyle, subDetailBoxStyle;
        private GUIStyle headerStyle, mutedStyle, smallMutedStyle, okStyle, warnStyle, redStyle, goldStyle, cyanStyle;
        private GUIStyle kpiTitleStyle, kpiValueOkStyle, kpiValueWarnStyle, kpiValueNetPosStyle, kpiValueNetNegStyle, kpiValueCountStyle;
        private GUIStyle rightAmountOkStyle, rightAmountRedStyle, rightDateStyle;
        private GUIStyle pillActiveStyle, pillIdleStyle, actionBtnStyle, dangerBtnStyle;

        private Texture2D ledgerMastheadIcon;
        private Texture2D tabAllIcon, tabMissionPayoutsIcon, tabStageIcon, tabAddonIcon;
        private Texture2D badgeIncomeIcon, badgeExpenseIcon, badgePoweredIcon, badgeParachuteIcon, badgeLostIcon, badgeLaunchIcon;

        internal Texture2D GetMastheadIcon()
        {
            EnsureStyles();
            return ledgerMastheadIcon;
        }

        private void EnsureStyles()
        {
            MceUiTheme theme = ContractBuilderVisuals.CurrentUiTheme;
            if (stylesInit && theme == lastTheme)
                return;

            DestroyTextures();

            stylesInit = true;
            lastTheme = theme;
            bool isAi = theme != MceUiTheme.VanillaKspUi;
            GUI.skin = HighLogic.Skin;

            Texture2D boxTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.15f, 0.17f, 0.21f, 0.96f), new Color(0.25f, 0.29f, 0.36f, 1f));
            Texture2D kpiTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.12f, 0.14f, 0.18f, 0.98f), new Color(0.24f, 0.29f, 0.37f, 1f));
            Texture2D rowTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.13f, 0.15f, 0.19f, 0.95f), new Color(0.23f, 0.27f, 0.34f, 1f));
            Texture2D launchTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.13f, 0.18f, 0.24f, 0.96f), new Color(0.25f, 0.35f, 0.46f, 1f));
            Texture2D subDetailTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.10f, 0.12f, 0.16f, 0.96f), new Color(0.21f, 0.25f, 0.31f, 1f));

            Texture2D pillIdleTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.21f, 0.25f, 0.31f, 1f), new Color(0.32f, 0.37f, 0.45f, 1f));
            Texture2D pillHoverTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.27f, 0.33f, 0.41f, 1f), new Color(0.42f, 0.50f, 0.62f, 1f));
            Texture2D pillActiveTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.16f, 0.36f, 0.52f, 1f), new Color(0.34f, 0.68f, 0.94f, 1f));
            Texture2D dangerNormalTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.48f, 0.17f, 0.17f, 1f), new Color(0.76f, 0.30f, 0.30f, 1f));
            Texture2D dangerHoverTex = MceUiThemeKit.MakeBorderedTex(ownedTextures, 12, new Color(0.62f, 0.22f, 0.22f, 1f), new Color(0.90f, 0.40f, 0.40f, 1f));

            boxStyle = MceUiThemeKit.CreateBoxStyle(isAi, boxTex, new RectOffset(8, 8, 6, 6));
            kpiCardStyle = MceUiThemeKit.CreateBoxStyle(isAi, kpiTex, new RectOffset(10, 10, 6, 6));
            rowStyle = MceUiThemeKit.CreateBoxStyle(isAi, rowTex, new RectOffset(9, 9, 6, 6));
            launchRowStyle = MceUiThemeKit.CreateBoxStyle(isAi, launchTex, new RectOffset(9, 9, 6, 6));
            subDetailBoxStyle = MceUiThemeKit.CreateBoxStyle(isAi, subDetailTex, new RectOffset(8, 8, 5, 5));

            headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(0.92f, 0.95f, 0.99f) } };
            cyanStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.45f, 0.85f, 1f) } };
            mutedStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, normal = { textColor = new Color(0.75f, 0.81f, 0.89f) } };
            smallMutedStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, wordWrap = true, normal = { textColor = new Color(0.64f, 0.71f, 0.80f) } };
            okStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.42f, 0.94f, 0.56f) } };
            goldStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.98f, 0.82f, 0.34f) } };
            warnStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.72f, 0.30f) } };
            redStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.45f, 0.42f) } };

            kpiTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.68f, 0.76f, 0.86f) } };
            kpiValueOkStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.42f, 0.95f, 0.58f) } };
            kpiValueWarnStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.72f, 0.34f) } };
            kpiValueNetPosStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.45f, 0.95f, 0.62f) } };
            kpiValueNetNegStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.46f, 0.42f) } };
            kpiValueCountStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.55f, 0.88f, 1f) } };

            rightAmountOkStyle = new GUIStyle(okStyle) { alignment = TextAnchor.MiddleRight };
            rightAmountRedStyle = new GUIStyle(redStyle) { alignment = TextAnchor.MiddleRight };
            rightDateStyle = new GUIStyle(mutedStyle) { alignment = TextAnchor.MiddleRight };

            pillActiveStyle = MceUiThemeKit.CreateButtonStyle(isAi, pillActiveTex, pillActiveTex, pillActiveTex, Color.white, new RectOffset(8, 8, 3, 3), 11);
            pillActiveStyle.fontStyle = FontStyle.Bold;
            pillActiveStyle.imagePosition = ImagePosition.ImageLeft;
            pillActiveStyle.wordWrap = false;
            if (!isAi)
            {
                pillActiveStyle.normal.textColor = new Color(0.45f, 0.95f, 0.60f);
                pillActiveStyle.hover.textColor = new Color(0.45f, 0.95f, 0.60f);
            }

            pillIdleStyle = MceUiThemeKit.CreateButtonStyle(isAi, pillIdleTex, pillHoverTex, pillActiveTex, new Color(0.86f, 0.90f, 0.96f), new RectOffset(8, 8, 3, 3), 11);
            pillIdleStyle.imagePosition = ImagePosition.ImageLeft;
            pillIdleStyle.wordWrap = false;

            actionBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, pillIdleTex, pillHoverTex, pillActiveTex, Color.white, new RectOffset(8, 8, 3, 3), 11);
            dangerBtnStyle = MceUiThemeKit.CreateButtonStyle(isAi, dangerNormalTex, dangerHoverTex, dangerHoverTex, Color.white, new RectOffset(8, 8, 3, 3), 11);
            dangerBtnStyle.fontStyle = FontStyle.Bold;
            if (!isAi)
                dangerBtnStyle.normal.textColor = new Color(1f, 0.45f, 0.40f);

            BuildProceduralIcons(theme);
        }

        internal void DestroyTextures()
        {
            MceUiThemeKit.DisposeAll(ownedTextures);
            ledgerMastheadIcon = null;
            tabAllIcon = null;
            tabMissionPayoutsIcon = null;
            tabStageIcon = null;
            tabAddonIcon = null;
            badgeIncomeIcon = null;
            badgeExpenseIcon = null;
            badgePoweredIcon = null;
            badgeParachuteIcon = null;
            badgeLostIcon = null;
            badgeLaunchIcon = null;
            stylesInit = false;
        }

        internal void Draw(float listHeight, float availableWidth = 790f, Action onClose = null)
        {
            EnsureStyles();
            if (availableWidth < 400f)
                availableWidth = 400f;

            IReadOnlyList<LaunchHistoryEntry> launches = StageRecoveryEngine.Launches;
            IReadOnlyList<RecoveryHistoryEntry> allStages = StageRecoveryEngine.History;
            IReadOnlyList<MC3LedgerTab> customTabs = MC3Api.GetRegisteredLedgerTabs();
            IReadOnlyList<MC3LedgerEntry> allExternal = GetExternalOnlyEntries();

            MC3LedgerTab activeCustomTab = ResolveActiveCustomTab(customTabs, allExternal);
            bool viewingUnifiedAll = string.Equals(activeCustomTabId, UnifiedAllTabId, StringComparison.Ordinal);
            bool viewingMissionPayouts = string.Equals(activeCustomTabId, MissionPayoutsTabId, StringComparison.Ordinal);
            bool viewingExternalAll = string.Equals(activeCustomTabId, ExternalAllTabId, StringComparison.Ordinal) && allExternal.Count > 0;
            bool viewingCustom = viewingUnifiedAll || viewingMissionPayouts || viewingExternalAll || activeCustomTab != null;

            IReadOnlyList<MC3LedgerEntry> activeCustomEntries = null;
            if (viewingUnifiedAll)
                activeCustomEntries = BuildUnifiedAllEntries(launches);
            else if (viewingMissionPayouts)
                activeCustomEntries = MC3Api.GetLedgerEntries(MC3LedgerService.MissionPayoutsCategory);
            else if (viewingExternalAll)
                activeCustomEntries = allExternal;
            else if (activeCustomTab != null)
                activeCustomEntries = MC3Api.GetLedgerEntries(activeCustomTab.CategoryOrModFilter);

            KpiSnapshot kpi = ComputeKpiSnapshot(launches, allStages, viewingCustom, viewingUnifiedAll, viewingMissionPayouts, viewingExternalAll, activeCustomTab, activeCustomEntries);

            // 1. Top 4-Card KPI Summary Strip
            DrawKpiStrip(kpi, availableWidth);
            GUILayout.Space(5f);

            // 2. Category Filter Pills + Extensible MC3Api Add-On P&L Tabs
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    DrawPill("All", tabAllIcon, viewingUnifiedAll, 54f, () =>
                    {
                        activeCustomTabId = UnifiedAllTabId;
                        expandedIndex = -1;
                        expandedLaunchIndex = -1;
                    }, "Show all Career income and expenses: Stage Recovery, Mission Payouts, launch costs, and add-ons.");
                    GUILayout.Space(3f);
                    DrawPill("Mission Payouts", tabMissionPayoutsIcon, viewingMissionPayouts, 122f, () =>
                    {
                        activeCustomTabId = MissionPayoutsTabId;
                        expandedIndex = -1;
                        expandedLaunchIndex = -1;
                    }, "Show contract advances, milestone rewards, and completion payouts.");
                    GUILayout.Space(3f);
                    DrawStageFilterPill("Launches", tabStageIcon, FilterMode.Launches, 84f, "Show vessel launch costs and linked stage recovery events grouped by flight.");
                    GUILayout.Space(3f);
                    DrawStageFilterPill("Stages", tabStageIcon, FilterMode.All, 72f, "Show all individual booster and stage recovery events.");
                    GUILayout.Space(3f);
                    DrawStageFilterPill("Recovered", badgeIncomeIcon, FilterMode.Recovered, 88f, "Show only stages that were successfully recovered.");
                    GUILayout.Space(3f);
                    DrawStageFilterPill("Powered", badgePoweredIcon, FilterMode.Powered, 82f, "Show stages recovered using powered landing engines.");
                    GUILayout.Space(3f);
                    DrawStageFilterPill("Parachute", badgeParachuteIcon, FilterMode.Parachute, 88f, "Show stages recovered using parachutes.");
                    GUILayout.Space(3f);
                    DrawStageFilterPill("Lost", badgeLostIcon, FilterMode.Lost, 60f, "Show stages that burned up or crashed without recovery.");

                    GUILayout.FlexibleSpace();
                    GUILayout.Label(
                        viewingCustom
                            ? string.Format("{0} entries", activeCustomEntries != null ? activeCustomEntries.Count : 0)
                            : string.Format("{0}/150 stages", allStages.Count),
                        mutedStyle);
                }

                if (customTabs.Count > 0 || allExternal.Count > 0)
                {
                    GUILayout.Space(4f);
                    DrawWrappedCustomTabPills(customTabs, activeCustomTab, allExternal, viewingExternalAll, availableWidth);
                }
            }

            GUILayout.Space(4f);

            // 3. Scrollable Transaction / Launch List
            scrollPos = listHeight <= 0f
                ? GUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true))
                : GUILayout.BeginScrollView(scrollPos, GUILayout.Height(listHeight));

            if (viewingMissionPayouts)
                DrawMissionPayoutsList(activeCustomEntries, availableWidth);
            else if (viewingCustom)
                DrawCustomLedgerList(activeCustomEntries, availableWidth);
            else if (filter == FilterMode.Launches)
                DrawLaunchesList(launches, allStages, availableWidth);
            else
                DrawStagesList(allStages, availableWidth);

            GUILayout.EndScrollView();

            GUILayout.Space(4f);

            // 4. Sleek 1-Line Footer (Scope Hint + Two-Click Clear History + Optional Close)
            DrawFooter(viewingCustom, viewingUnifiedAll, viewingMissionPayouts, activeCustomTab, onClose);
        }

        private KpiSnapshot ComputeKpiSnapshot(
            IReadOnlyList<LaunchHistoryEntry> launches,
            IReadOnlyList<RecoveryHistoryEntry> allStages,
            bool viewingCustom,
            bool viewingUnifiedAll,
            bool viewingMissionPayouts,
            bool viewingExternalAll,
            MC3LedgerTab activeCustomTab,
            IReadOnlyList<MC3LedgerEntry> customEntries)
        {
            KpiSnapshot kpi = new KpiSnapshot();

            if (viewingCustom)
            {
                int count = customEntries != null ? customEntries.Count : 0;
                int creditCount = 0;
                int debitCount = 0;
                for (int i = 0; i < count; i++)
                {
                    MC3LedgerEntry e = customEntries[i];
                    if (e == null || double.IsNaN(e.DeltaFunds) || double.IsInfinity(e.DeltaFunds))
                        continue;

                    if (e.DeltaFunds >= 0.0)
                    {
                        kpi.Credits += e.DeltaFunds;
                        creditCount++;
                    }
                    else
                    {
                        kpi.Debits += -e.DeltaFunds;
                        debitCount++;
                    }
                }

                kpi.Net = kpi.Credits - kpi.Debits;
                kpi.Count = count;
                double avg = count > 0 ? kpi.Net / count : 0.0;
                string scopeName = viewingUnifiedAll
                    ? "All Records"
                    : (viewingMissionPayouts
                        ? "Mission Payouts"
                        : (viewingExternalAll ? "All Add-Ons" : (activeCustomTab != null ? activeCustomTab.TabTitle : "Category")));
                kpi.CreditsSub = string.Format("{0} credit(s)", creditCount);
                kpi.DebitsSub = string.Format("{0} debit(s)", debitCount);
                kpi.NetSub = scopeName;
                kpi.CountSub = count > 0 ? string.Format("Avg: {0}${1:N0}", avg >= 0 ? "+" : "-", Math.Abs(avg)) : "No entries";
                return kpi;
            }

            if (filter == FilterMode.Launches)
            {
                double grossSpend = 0.0;
                for (int i = 0; i < launches.Count; i++)
                {
                    double c = launches[i].LaunchCost;
                    if (!double.IsNaN(c) && !double.IsInfinity(c))
                        grossSpend += Math.Max(0.0, c);
                }

                double totalRefunds = 0.0;
                double cleanupDebits = 0.0;
                for (int i = 0; i < allStages.Count; i++)
                {
                    double nr = allStages[i].NetRefund;
                    if (double.IsNaN(nr) || double.IsInfinity(nr))
                        continue;
                    if (nr >= 0.0) totalRefunds += nr;
                    else cleanupDebits += -nr;
                }

                kpi.Credits = totalRefunds;
                kpi.Debits = grossSpend + cleanupDebits;
                kpi.Net = kpi.Credits - kpi.Debits;
                kpi.Count = launches.Count;
                double savingsPct = grossSpend > 1.0 ? Math.Max(0.0, (totalRefunds / grossSpend) * 100.0) : 0.0;
                double avgLaunch = launches.Count > 0 ? totalRefunds / launches.Count : 0.0;

                kpi.CreditsSub = string.Format("{0} stage events", allStages.Count);
                kpi.DebitsSub = cleanupDebits > 0.5 ? "Launches + cleanup" : "Gross launch spend";
                kpi.NetSub = string.Format("Savings: {0:0.#}%", savingsPct);
                kpi.CountSub = launches.Count > 0 ? string.Format("Avg rec: +${0:N0}", avgLaunch) : "No launches";
                return kpi;
            }

            int matched = 0;
            int okCount = 0;
            int lostCount = 0;
            for (int i = 0; i < allStages.Count; i++)
            {
                RecoveryHistoryEntry e = allStages[i];
                if (!MatchesFilter(e))
                    continue;

                matched++;
                if (e.Recovered) okCount++;
                else lostCount++;

                // Bug fix — Lesson learned: NetRefund already has recovery fees deducted on recovered stages
                // and already equals -TotalFees on lost stages; adding TotalFees here double-counted lost
                // cleanup fees and broke Credits - Debits == Net on all stage-filtered tabs.
                if (!double.IsNaN(e.NetRefund) && !double.IsInfinity(e.NetRefund))
                {
                    if (e.NetRefund >= 0.0) kpi.Credits += e.NetRefund;
                    else kpi.Debits += -e.NetRefund;
                }
            }

            double sumNet = 0.0;
            for (int i = 0; i < allStages.Count; i++)
            {
                if (!MatchesFilter(allStages[i]))
                    continue;
                double nr = allStages[i].NetRefund;
                if (!double.IsNaN(nr) && !double.IsInfinity(nr))
                    sumNet += nr;
            }

            kpi.Net = sumNet;
            kpi.Count = matched;
            double avgStage = matched > 0 ? sumNet / matched : 0.0;
            kpi.CreditsSub = string.Format("{0} recovered", okCount);
            kpi.DebitsSub = "Lost stage cleanup";
            kpi.NetSub = string.Format("{0} ok / {1} lost", okCount, lostCount);
            kpi.CountSub = matched > 0 ? string.Format("Avg: {0}${1:N0}", avgStage >= 0 ? "+" : "-", Math.Abs(avgStage)) : "No stages";
            return kpi;
        }

        private void DrawKpiStrip(KpiSnapshot kpi, float availableWidth)
        {
            using (new GUILayout.HorizontalScope())
            {
                DrawKpiCard(
                    "TOTAL CREDITS / REVENUE",
                    string.Format("+${0:N0}", kpi.Credits),
                    kpi.CreditsSub,
                    kpiValueOkStyle,
                    badgeIncomeIcon);

                GUILayout.Space(5f);

                DrawKpiCard(
                    "TOTAL DEBITS / EXPENSES",
                    kpi.Debits > 0.5 ? string.Format("-${0:N0}", kpi.Debits) : "$0",
                    kpi.DebitsSub,
                    kpi.Debits > 0.5 ? kpiValueWarnStyle : mutedStyle,
                    badgeExpenseIcon);

                GUILayout.Space(5f);

                DrawKpiCard(
                    "NET PROFIT / LOSS",
                    string.Format("{0}${1:N0}", kpi.Net >= 0 ? "+" : "-", Math.Abs(kpi.Net)),
                    kpi.NetSub,
                    kpi.Net >= 0 ? kpiValueNetPosStyle : kpiValueNetNegStyle,
                    ledgerMastheadIcon);

                GUILayout.Space(5f);

                DrawKpiCard(
                    "RECORDED ENTRIES",
                    kpi.Count.ToString("N0"),
                    kpi.CountSub,
                    kpiValueCountStyle,
                    tabAllIcon);
            }
        }

        private void DrawKpiCard(string title, string value, string subtitle, GUIStyle valueStyle, Texture2D icon)
        {
            using (new GUILayout.VerticalScope(kpiCardStyle, GUILayout.ExpandWidth(true)))
            {
                using (new GUILayout.HorizontalScope())
                {
                    if (icon != null)
                    {
                        MceUiThemeKit.DrawInlineIcon(icon, 14f);
                        GUILayout.Space(4f);
                    }
                    GUILayout.Label(title, kpiTitleStyle);
                }
                GUILayout.Space(1f);
                GUILayout.Label(value, valueStyle);
                GUILayout.Label(subtitle ?? string.Empty, smallMutedStyle);
            }
        }

        private void DrawFooter(bool viewingCustom, bool viewingUnifiedAll, bool viewingMissionPayouts, MC3LedgerTab activeCustomTab, Action onClose)
        {
            if (confirmClear && Time.unscaledTime > confirmClearExpire)
                confirmClear = false;
#if MC3_DEV
            if (!string.IsNullOrEmpty(devImportStatus) && Time.unscaledTime > devImportStatusExpire)
                devImportStatus = null;
#endif

            using (new GUILayout.HorizontalScope())
            {
                string scopeHint = viewingUnifiedAll
                    ? "Viewing unified ledger (Stage Recovery, Mission Payouts & Add-Ons)."
                    : (viewingMissionPayouts
                        ? "Viewing Mission Payouts (contract advances, milestones & completions)."
                        : (viewingCustom
                            ? string.Format("Viewing {0} transactions.", activeCustomTab != null ? activeCustomTab.TabTitle : "Add-On")
                            : "Click any Launch or Stage row to expand itemized recovery fees."));

                string statusText = confirmClear
                    ? "Click again within 4s to confirm clearing history."
#if MC3_DEV
                    : (!string.IsNullOrEmpty(devImportStatus) ? devImportStatus : scopeHint);
#else
                    : scopeHint;
#endif
                GUILayout.Label(statusText, confirmClear ? warnStyle : smallMutedStyle);
                GUILayout.FlexibleSpace();

#if MC3_DEV
                if (GUILayout.Button(new GUIContent("Import Finished Contracts", "Scan completed contracts in this Career save and backfill any missing Mission Payouts."), actionBtnStyle, GUILayout.Width(174f), GUILayout.Height(24f)))
                {
                    // Bug fix — Lesson learned: Manual backfill must immediately persist to MC3_FinanceLedger.cfg
                    // so entries survive quitting without a subsequent scene transition.
                    MC3ContractPayoutTracker.ResetSessionState();
                    int imported = MC3ContractPayoutTracker.BackfillFinishedContracts();
                    MC3LedgerService.FinishedContractsImported = true;
                    MC3LedgerService.FinishedContractsImportVersion = MC3LedgerService.CurrentFinishedImportVersion;
                    MC3LedgerService.SaveExternalFile();
                    devImportStatus = imported > 0
                        ? string.Format("Imported {0} finished contract(s).", imported)
                        : "No new finished contracts to import.";
                    devImportStatusExpire = Time.unscaledTime + 4.0f;
                }
                GUILayout.Space(6f);
#endif

                string clearLabel = confirmClear ? "Confirm Clear?" : "Clear History";
                string clearTip = confirmClear
                    ? "Click again now to permanently clear entries from the active ledger view."
                    : "Clear entries from the currently selected ledger view (asks for confirmation).";
                GUIStyle clearStyle = confirmClear ? dangerBtnStyle : actionBtnStyle;
                if (GUILayout.Button(new GUIContent(clearLabel, clearTip), clearStyle, GUILayout.Width(116f), GUILayout.Height(24f)))
                {
                    if (!confirmClear)
                    {
                        confirmClear = true;
                        confirmClearExpire = Time.unscaledTime + 4.0f;
                    }
                    else
                    {
                        if (viewingUnifiedAll)
                        {
                            MC3LedgerService.ClearExternalEntries();
                            StageRecoveryEngine.ClearHistory();
                            MC3ContractPayoutTracker.SuppressAutoBackfillForSession();
                            MC3LedgerService.SaveExternalFile();
                        }
                        else if (viewingMissionPayouts)
                        {
                            MC3LedgerService.ClearMissionPayouts();
                            MC3ContractPayoutTracker.SuppressAutoBackfillForSession();
                            MC3LedgerService.SaveExternalFile();
                        }
                        else if (viewingCustom)
                        {
                            MC3LedgerService.ClearExternalEntries();
                            MC3ContractPayoutTracker.SuppressAutoBackfillForSession();
                            MC3LedgerService.SaveExternalFile();
                        }
                        else
                        {
                            StageRecoveryEngine.ClearHistory();
                        }
                        expandedIndex = -1;
                        expandedLaunchIndex = -1;
                        confirmClear = false;
                    }
                }

                if (onClose != null)
                {
                    GUILayout.Space(6f);
                    if (GUILayout.Button(new GUIContent("Close", "Close the Career Finance Ledger window."), actionBtnStyle, GUILayout.Width(82f), GUILayout.Height(24f)))
                        onClose();
                }
            }
        }

        private void DrawLaunchesList(IReadOnlyList<LaunchHistoryEntry> launches, IReadOnlyList<RecoveryHistoryEntry> all, float availableWidth)
        {
            if (launches.Count == 0)
            {
                using (new GUILayout.VerticalScope(rowStyle))
                {
                    GUILayout.Label("No launches recorded yet in this career save.", mutedStyle);
                }
                return;
            }

            bool compact = availableWidth < 740f;

            for (int i = 0; i < launches.Count; i++)
            {
                LaunchHistoryEntry l = launches[i];
                double recoveredSum = 0.0;
                int linkedCount = 0;
                for (int j = 0; j < all.Count; j++)
                {
                    if (l.LaunchUt > 0 && Math.Abs(all[j].LaunchUt - l.LaunchUt) < 0.01)
                    {
                        linkedCount++;
                        recoveredSum += all[j].NetRefund;
                    }
                }

                double netCost = l.LaunchCost - recoveredSum;
                bool isExpanded = expandedLaunchIndex == i;

                using (new GUILayout.VerticalScope(launchRowStyle))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(isExpanded ? "\u25be" : "\u25b8", actionBtnStyle, GUILayout.Width(24f), GUILayout.Height(22f)))
                        {
                            expandedLaunchIndex = isExpanded ? -1 : i;
                            expandedIndex = -1;
                        }
                        GUILayout.Space(4f);
                        MceUiThemeKit.DrawInlineIcon(badgeLaunchIcon, 16f);
                        GUILayout.Space(4f);
                        GUILayout.Label("LAUNCH", cyanStyle, GUILayout.Width(60f));
                        GUILayout.Label(string.Format("{0} ({1})", l.CraftName, l.LaunchSite), headerStyle, GUILayout.ExpandWidth(true));
                        GUILayout.Label(FormatKspDate(l.UtSeconds), rightDateStyle, GUILayout.Width(compact ? 64f : 76f));
                        GUILayout.Space(6f);
                        GUILayout.Label(string.Format("Cost: ${0:N0}", l.LaunchCost), mutedStyle, GUILayout.Width(compact ? 98f : 114f));
                        GUILayout.Label(
                            string.Format("Rec: {0}${1:N0}", recoveredSum >= 0 ? "+" : "-", Math.Abs(recoveredSum)),
                            recoveredSum > 0 ? rightAmountOkStyle : (recoveredSum < 0 ? rightAmountRedStyle : rightDateStyle),
                            GUILayout.Width(compact ? 96f : 112f));
                        GUILayout.Space(6f);
                        GUILayout.Label(string.Format("Net: ${0:N0}", netCost), netCost < l.LaunchCost ? rightAmountOkStyle : headerStyle, GUILayout.Width(compact ? 96f : 112f));
                    }

                    if (isExpanded)
                    {
                        GUILayout.Space(4f);
                        if (linkedCount == 0)
                        {
                            GUILayout.Label("No stage recovery events linked to this flight yet.", mutedStyle);
                        }
                        else
                        {
                            for (int j = 0; j < all.Count; j++)
                            {
                                if (l.LaunchUt > 0 && Math.Abs(all[j].LaunchUt - l.LaunchUt) < 0.01)
                                {
                                    DrawRow(j, all[j], availableWidth);
                                    GUILayout.Space(2f);
                                }
                            }
                        }
                    }
                }

                GUILayout.Space(4f);
            }
        }

        private void DrawStagesList(IReadOnlyList<RecoveryHistoryEntry> all, float availableWidth)
        {
            int shown = 0;
            for (int i = 0; i < all.Count; i++)
            {
                RecoveryHistoryEntry e = all[i];
                if (!MatchesFilter(e))
                    continue;

                shown++;
                DrawRow(i, e, availableWidth);
                GUILayout.Space(4f);
            }

            if (shown == 0)
            {
                using (new GUILayout.VerticalScope(rowStyle))
                {
                    GUILayout.Label(
                        all.Count == 0
                            ? "No stage recovery events recorded yet in this career save."
                            : "No entries match the selected filter.",
                        mutedStyle);
                }
            }
        }

        private void DrawStageFilterPill(string label, Texture2D icon, FilterMode mode, float width, string tooltip = null)
        {
            bool active = string.IsNullOrEmpty(activeCustomTabId) && filter == mode;
            DrawPill(label, icon, active, width, () =>
            {
                activeCustomTabId = null;
                filter = mode;
                expandedIndex = -1;
                expandedLaunchIndex = -1;
            }, tooltip);
        }

        private void DrawPill(string label, Texture2D icon, bool active, float width, Action onClick, string tooltip = null)
        {
            string text = icon != null ? " " + label : label;
            GUIContent content = string.IsNullOrEmpty(tooltip)
                ? (icon != null ? new GUIContent(text, icon) : new GUIContent(text))
                : new GUIContent(text, icon, tooltip);
            if (GUILayout.Button(content, active ? pillActiveStyle : pillIdleStyle, GUILayout.MinWidth(width), GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                onClick?.Invoke();
        }

        // Bug fix — Lesson learned: The unified All tab must include vehicle launch expenses
        // alongside Mission Payouts, Stage Recovery events, and Add-On P&L so Credits - Debits == Net.
        private static IReadOnlyList<MC3LedgerEntry> BuildUnifiedAllEntries(IReadOnlyList<LaunchHistoryEntry> launches)
        {
            IReadOnlyList<MC3LedgerEntry> baseEntries = MC3Api.GetLedgerEntries(null);
            List<MC3LedgerEntry> combined = new List<MC3LedgerEntry>(baseEntries.Count + (launches != null ? launches.Count : 0));
            for (int i = 0; i < baseEntries.Count; i++)
            {
                if (baseEntries[i] != null)
                    combined.Add(baseEntries[i]);
            }

            if (launches != null)
            {
                for (int i = 0; i < launches.Count; i++)
                {
                    LaunchHistoryEntry l = launches[i];
                    if (l == null || double.IsNaN(l.LaunchCost) || double.IsInfinity(l.LaunchCost) || l.LaunchCost <= 0.0)
                        continue;

                    string craft = string.IsNullOrWhiteSpace(l.CraftName) ? "Vessel" : l.CraftName.Trim();
                    string desc = string.IsNullOrWhiteSpace(l.LaunchSite)
                        ? craft
                        : string.Format("{0} ({1})", craft, l.LaunchSite.Trim());
                    double ut = l.UtSeconds > 0.0 ? l.UtSeconds : l.LaunchUt;

                    combined.Add(new MC3LedgerEntry
                    {
                        EntryId = "launch_" + i,
                        ModId = MC3LedgerService.DefaultCoreModId,
                        Category = "Launch",
                        Description = desc,
                        DeltaFunds = -l.LaunchCost,
                        UT = ut > 0.0 ? ut : 0.0,
                        IsStageRecovery = false
                    });
                }
            }

            combined.Sort((a, b) => b.UT.CompareTo(a.UT));
            return combined;
        }

        private static IReadOnlyList<MC3LedgerEntry> GetExternalOnlyEntries()
        {
            IReadOnlyList<MC3LedgerEntry> all = MC3Api.GetLedgerEntries(null);
            List<MC3LedgerEntry> ext = new List<MC3LedgerEntry>();
            for (int i = 0; i < all.Count; i++)
            {
                MC3LedgerEntry entry = all[i];
                if (entry != null &&
                    !entry.IsStageRecovery &&
                    !string.Equals(entry.Category, MC3LedgerService.MissionPayoutsCategory, StringComparison.OrdinalIgnoreCase))
                {
                    ext.Add(entry);
                }
            }
            return ext;
        }

        private MC3LedgerTab ResolveActiveCustomTab(IReadOnlyList<MC3LedgerTab> tabs, IReadOnlyList<MC3LedgerEntry> allExternal)
        {
            if (string.IsNullOrEmpty(activeCustomTabId) ||
                string.Equals(activeCustomTabId, UnifiedAllTabId, StringComparison.Ordinal) ||
                string.Equals(activeCustomTabId, MissionPayoutsTabId, StringComparison.Ordinal))
            {
                return null;
            }

            if (string.Equals(activeCustomTabId, ExternalAllTabId, StringComparison.Ordinal))
            {
                if (allExternal.Count == 0)
                    activeCustomTabId = null;
                return null;
            }

            for (int i = 0; i < tabs.Count; i++)
            {
                MC3LedgerTab t = tabs[i];
                if (t != null && string.Equals(t.TabId, activeCustomTabId, StringComparison.OrdinalIgnoreCase))
                    return t;
            }

            activeCustomTabId = null;
            return null;
        }

        private void DrawWrappedCustomTabPills(
            IReadOnlyList<MC3LedgerTab> customTabs,
            MC3LedgerTab activeCustomTab,
            IReadOnlyList<MC3LedgerEntry> allExternal,
            bool viewingExternalAll,
            float availableWidth)
        {
            List<PillDescriptor> pills = new List<PillDescriptor>(customTabs.Count + 1);
            for (int i = 0; i < customTabs.Count; i++)
            {
                MC3LedgerTab tab = customTabs[i];
                if (tab == null) continue;
                string capturedId = tab.TabId;
                bool isSelected = activeCustomTab != null && string.Equals(activeCustomTab.TabId, capturedId, StringComparison.OrdinalIgnoreCase);
                float pillW = Math.Max(98f, Math.Min(195f, 38f + tab.TabTitle.Length * 7.2f));
                pills.Add(new PillDescriptor
                {
                    Label = tab.TabTitle,
                    Icon = tabAddonIcon,
                    Width = pillW,
                    Selected = isSelected,
                    OnClick = () =>
                    {
                        activeCustomTabId = capturedId;
                        expandedIndex = -1;
                        expandedLaunchIndex = -1;
                    }
                });
            }

            if (allExternal.Count > 0)
            {
                pills.Add(new PillDescriptor
                {
                    Label = "All Add-Ons",
                    Icon = tabAllIcon,
                    Width = 112f,
                    Selected = viewingExternalAll,
                    OnClick = () =>
                    {
                        activeCustomTabId = ExternalAllTabId;
                        expandedIndex = -1;
                        expandedLaunchIndex = -1;
                    }
                });
            }

            const float prefixLabelW = 78f;
            float rowBudget = Math.Max(220f, availableWidth - 20f);
            List<List<PillDescriptor>> rows = new List<List<PillDescriptor>>();
            List<PillDescriptor> currentRow = new List<PillDescriptor>();
            float usedW = prefixLabelW + 4f;

            for (int i = 0; i < pills.Count; i++)
            {
                PillDescriptor p = pills[i];
                float needed = p.Width + 4f;
                if (currentRow.Count > 0 && usedW + needed > rowBudget)
                {
                    rows.Add(currentRow);
                    currentRow = new List<PillDescriptor>();
                    usedW = 0f;
                }
                currentRow.Add(p);
                usedW += needed;
            }
            if (currentRow.Count > 0)
                rows.Add(currentRow);

            bool useScroll = rows.Count > 3;
            if (useScroll)
                customPillScrollPos = GUILayout.BeginScrollView(customPillScrollPos, GUILayout.Height(84f));

            for (int r = 0; r < rows.Count; r++)
            {
                using (new GUILayout.HorizontalScope())
                {
                    if (r == 0)
                        GUILayout.Label("Add-On P&L:", mutedStyle, GUILayout.Width(prefixLabelW));

                    List<PillDescriptor> row = rows[r];
                    for (int c = 0; c < row.Count; c++)
                    {
                        PillDescriptor p = row[c];
                        if (c > 0) GUILayout.Space(3f);
                        GUIContent content = p.Icon != null ? new GUIContent(" " + p.Label, p.Icon) : new GUIContent(p.Label);
                        if (GUILayout.Button(content, p.Selected ? pillActiveStyle : pillIdleStyle, GUILayout.MinWidth(p.Width), GUILayout.ExpandWidth(false), GUILayout.Height(24f)))
                            p.OnClick?.Invoke();
                    }
                    GUILayout.FlexibleSpace();
                }
                if (r < rows.Count - 1)
                    GUILayout.Space(2f);
            }

            if (useScroll)
                GUILayout.EndScrollView();
        }

        private void DrawMissionPayoutsList(IReadOnlyList<MC3LedgerEntry> entries, float availableWidth)
        {
            if (entries == null || entries.Count == 0)
            {
                using (new GUILayout.VerticalScope(rowStyle))
                {
                    GUILayout.Label("No mission payouts recorded yet in this career save.", mutedStyle);
                }
                return;
            }

            bool compact = availableWidth < 720f;
            float typeWidth = compact ? 124f : 152f;
            float dateWidth = compact ? 66f : 78f;
            float deltaWidth = compact ? 94f : 112f;

            for (int i = 0; i < entries.Count; i++)
            {
                MC3LedgerEntry e = entries[i];
                if (e == null) continue;

                string payoutType = "Mission Payout";
                string contractTitle = e.Description ?? string.Empty;
                int sepIdx = contractTitle.IndexOf(" \u2014 ", StringComparison.Ordinal);
                if (sepIdx > 0)
                {
                    payoutType = contractTitle.Substring(0, sepIdx).Trim();
                    contractTitle = contractTitle.Substring(sepIdx + 3).Trim();
                }

                bool positive = e.DeltaFunds >= 0.0;
                GUIStyle typeStyle = string.Equals(payoutType, MC3ContractPayoutTracker.PayoutTypeCompletion, StringComparison.OrdinalIgnoreCase)
                    ? okStyle
                    : (string.Equals(payoutType, MC3ContractPayoutTracker.PayoutTypeMilestone, StringComparison.OrdinalIgnoreCase)
                        ? goldStyle
                        : cyanStyle);
                Texture2D rowIcon = string.Equals(payoutType, MC3ContractPayoutTracker.PayoutTypeCompletion, StringComparison.OrdinalIgnoreCase)
                    ? badgeIncomeIcon
                    : tabMissionPayoutsIcon;

                string dateText = FormatKspDate(e.UT);
                string deltaText = string.Format("{0}${1:N0}", positive ? "+" : "-", Math.Abs(e.DeltaFunds));

                using (new GUILayout.VerticalScope(rowStyle))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        MceUiThemeKit.DrawInlineIcon(rowIcon, 16f);
                        GUILayout.Space(5f);
                        GUILayout.Label(payoutType.ToUpperInvariant(), typeStyle, GUILayout.Width(typeWidth));
                        GUILayout.Label(contractTitle, headerStyle, GUILayout.ExpandWidth(true));
                        GUILayout.Space(6f);
                        GUILayout.Label(dateText, rightDateStyle, GUILayout.Width(dateWidth));
                        GUILayout.Space(6f);
                        GUILayout.Label(deltaText, positive ? rightAmountOkStyle : rightAmountRedStyle, GUILayout.Width(deltaWidth));
                    }
                }

                GUILayout.Space(3f);
            }
        }

        private void DrawCustomLedgerList(IReadOnlyList<MC3LedgerEntry> entries, float availableWidth)
        {
            if (entries == null || entries.Count == 0)
            {
                using (new GUILayout.VerticalScope(rowStyle))
                {
                    GUILayout.Label("No transactions recorded in this category yet.", mutedStyle);
                }
                return;
            }

            bool compact = availableWidth < 720f;
            float catWidth = compact ? 98f : 122f;
            float dateWidth = compact ? 66f : 78f;
            float deltaWidth = compact ? 94f : 112f;

            for (int i = 0; i < entries.Count; i++)
            {
                MC3LedgerEntry e = entries[i];
                if (e == null) continue;

                bool positive = e.DeltaFunds >= 0.0;
                bool isLaunch = string.Equals(e.Category, "Launch", StringComparison.OrdinalIgnoreCase);
                Texture2D badge = isLaunch
                    ? badgeLaunchIcon
                    : (e.IsStageRecovery
                        ? (positive ? badgeParachuteIcon : badgeLostIcon)
                        : (positive ? badgeIncomeIcon : badgeExpenseIcon));

                string catLabel = string.IsNullOrEmpty(e.Category)
                    ? "GENERAL"
                    : (string.Equals(e.Category, MC3LedgerService.MissionPayoutsCategory, StringComparison.OrdinalIgnoreCase)
                        ? "MISSION PAYOUT"
                        : e.Category.ToUpperInvariant());
                string dateText = FormatKspDate(e.UT);
                string deltaText = string.Format("{0}${1:N0}", positive ? "+" : "-", Math.Abs(e.DeltaFunds));

                using (new GUILayout.VerticalScope(rowStyle))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        MceUiThemeKit.DrawInlineIcon(badge, 16f);
                        GUILayout.Space(5f);
                        GUILayout.Label(catLabel, positive ? cyanStyle : warnStyle, GUILayout.Width(catWidth));
                        GUILayout.Label(e.Description ?? string.Empty, headerStyle, GUILayout.ExpandWidth(true));
                        if (!compact && !string.IsNullOrEmpty(e.ModId))
                        {
                            GUILayout.Space(6f);
                            GUILayout.Label(e.ModId, mutedStyle, GUILayout.Width(130f));
                        }
                        GUILayout.Space(6f);
                        GUILayout.Label(dateText, rightDateStyle, GUILayout.Width(dateWidth));
                        GUILayout.Space(6f);
                        GUILayout.Label(deltaText, positive ? rightAmountOkStyle : rightAmountRedStyle, GUILayout.Width(deltaWidth));
                    }
                }

                GUILayout.Space(3f);
            }
        }

        private bool MatchesFilter(RecoveryHistoryEntry e)
        {
            switch (filter)
            {
                case FilterMode.Recovered: return e.Recovered;
                case FilterMode.Powered: return e.Recovered && e.Method == "Powered";
                case FilterMode.Parachute: return e.Recovered && e.Method == "Parachute";
                case FilterMode.Lost: return !e.Recovered;
                default: return true;
            }
        }

        private void DrawRow(int index, RecoveryHistoryEntry e, float availableWidth)
        {
            bool isExpanded = expandedIndex == index;
            bool compact = availableWidth < 740f;
            GUIStyle badgeStyle = e.Method == "Powered" ? okStyle : (e.Method == "Parachute" ? goldStyle : redStyle);
            Texture2D rowIcon = e.Method == "Powered"
                ? badgePoweredIcon
                : (e.Method == "Parachute" ? badgeParachuteIcon : badgeLostIcon);
            string badgeText = e.Method == "Powered"
                ? (e.IsOrbital ? "POWERED ORBITAL" : "POWERED SPACEX")
                : (e.Method == "Parachute" ? "PARACHUTE" : "LOST");

            string stageText = e.UnitCount > 1 ? string.Format("{0} (x{1})", e.StageName, e.UnitCount) : e.StageName;
            string dateText = FormatKspDate(e.UtSeconds);

            using (new GUILayout.VerticalScope(rowStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(isExpanded ? "\u25be" : "\u25b8", actionBtnStyle, GUILayout.Width(24f), GUILayout.Height(22f)))
                        expandedIndex = isExpanded ? -1 : index;
                    GUILayout.Space(4f);
                    MceUiThemeKit.DrawInlineIcon(rowIcon, 16f);
                    GUILayout.Space(4f);
                    GUILayout.Label(badgeText, badgeStyle, GUILayout.Width(compact ? 112f : 128f));
                    GUILayout.Label(string.Format("{0}  \u2022  {1}", e.CraftName, stageText), headerStyle, GUILayout.ExpandWidth(true));
                    GUILayout.Space(6f);
                    GUILayout.Label(dateText, rightDateStyle, GUILayout.Width(compact ? 64f : 76f));
                    GUILayout.Label(string.Format("{0:N0} km", e.DistanceKm), rightDateStyle, GUILayout.Width(compact ? 58f : 66f));
                    GUILayout.Label(string.Format("Fees: -${0:N0}", e.TotalFees), e.TotalFees > 0 ? warnStyle : mutedStyle, GUILayout.Width(compact ? 88f : 102f));
                    GUILayout.Space(4f);

                    string netText = e.Recovered
                        ? string.Format("+${0:N0}", e.NetRefund)
                        : (e.NetRefund < 0 ? string.Format("-${0:N0}", -e.NetRefund) : "$0");
                    GUILayout.Label(netText, e.Recovered ? rightAmountOkStyle : rightAmountRedStyle, GUILayout.Width(compact ? 82f : 94f));
                }

                if (!e.Recovered && !string.IsNullOrEmpty(e.Reason))
                    GUILayout.Label("Reason: " + e.Reason, mutedStyle);

                if (isExpanded)
                {
                    GUILayout.Space(4f);
                    using (new GUILayout.VerticalScope(subDetailBoxStyle))
                    {
                        GUILayout.Label(string.Format("Gross Stage Value: ${0:N0}   |   Method: {1}", e.GrossValue, e.Reason), headerStyle);
                        GUILayout.Label(
                            string.Format("Transport: -${0:N0}   |   Manpower: -${1:N0}   |   Purge/Safety: -${2:N0}   |   Refurb: -${3:N0}",
                                e.TransportFee, e.ManpowerFee, e.CleanupFee, e.RefurbFee),
                            mutedStyle);
                        if (e.ThermalFee > 0 || e.ThermalPct > 0)
                        {
                            GUILayout.Label(
                                string.Format("Re-entry Heat Damage ({0}% {1}): -${2:N0}",
                                    e.ThermalPct, e.IsThermallyShielded ? "TPS Shielded" : "No Heat Shielding", e.ThermalFee),
                                warnStyle);
                        }
                    }
                }
            }
        }

        private static string FormatKspDate(double utSeconds)
        {
            if (utSeconds < 0 || double.IsNaN(utSeconds) || double.IsInfinity(utSeconds)) utSeconds = 0;
            int secondsPerDay = KSPUtil.dateTimeFormatter != null ? KSPUtil.dateTimeFormatter.Day : 21600;
            int daysPerYear = KSPUtil.dateTimeFormatter != null ? (KSPUtil.dateTimeFormatter.Year / Math.Max(1, secondsPerDay)) : 426;
            int totalDays = (int)(utSeconds / Math.Max(1, secondsPerDay));
            int year = (totalDays / Math.Max(1, daysPerYear)) + 1;
            int day = (totalDays % Math.Max(1, daysPerYear)) + 1;
            return string.Format("Y{0} D{1}", year, day);
        }

        #region Procedural Icons (16x16 & 18x18)

        private void BuildProceduralIcons(MceUiTheme theme)
        {
            MceUiThemeKit.Palette pal = new MceUiThemeKit.Palette(theme);
            ledgerMastheadIcon = BuildLedger18(pal);
            tabAllIcon = BuildTabAll16(pal);
            tabMissionPayoutsIcon = BuildTabMissionPayouts16(pal);
            tabStageIcon = BuildTabStage16(pal);
            tabAddonIcon = BuildTabAddon16(pal);
            badgeIncomeIcon = BuildBadgeIncome16(pal);
            badgeExpenseIcon = BuildBadgeExpense16(pal);
            badgePoweredIcon = BuildBadgePowered16(pal);
            badgeParachuteIcon = BuildBadgeParachute16(pal);
            badgeLostIcon = BuildBadgeLost16(pal);
            badgeLaunchIcon = BuildBadgeLaunch16(pal);
        }

        private Texture2D BuildLedger18(MceUiThemeKit.Palette pal)
        {
            const int s = 18;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 3, 2, 12, 14, pal.Secondary);
            MceUiThemeKit.DrawRect(p, s, 5, 12, 8, 2, pal.Accent);
            MceUiThemeKit.DrawRect(p, s, 5, 9, 8, 2, pal.Success);
            MceUiThemeKit.DrawRect(p, s, 5, 6, 5, 1, pal.Primary);
            MceUiThemeKit.DrawRect(p, s, 5, 4, 7, 1, pal.Success);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildTabAll16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 2, 10, 12, 2, pal.Primary);
            MceUiThemeKit.DrawRect(p, s, 2, 6, 12, 2, pal.Success);
            MceUiThemeKit.DrawRect(p, s, 2, 2, 12, 2, pal.Accent);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildTabMissionPayouts16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.0f, pal.Accent);
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 3.8f, pal.Success);
            MceUiThemeKit.DrawRect(p, s, 7, 5, 2, 6, pal.White);
            MceUiThemeKit.DrawRect(p, s, 5, 7, 6, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildTabStage16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawArc(p, s, 7.5f, 9f, 5.2f, 15f, 165f, pal.Accent);
            MceUiThemeKit.DrawLine(p, s, 3, 9, 7, 5, pal.Slate);
            MceUiThemeKit.DrawLine(p, s, 12, 9, 8, 5, pal.Slate);
            MceUiThemeKit.DrawRect(p, s, 6, 2, 4, 4, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildTabAddon16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 2, 3, 7, 8, pal.Primary);
            MceUiThemeKit.DrawRect(p, s, 9, 5, 4, 4, pal.Accent);
            MceUiThemeKit.DrawRect(p, s, 5, 11, 3, 3, pal.Success);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildBadgeIncome16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.2f, pal.Success);
            MceUiThemeKit.DrawRect(p, s, 7, 4, 2, 8, pal.White);
            MceUiThemeKit.DrawRect(p, s, 4, 7, 8, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildBadgeExpense16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.2f, pal.Warning);
            MceUiThemeKit.DrawRect(p, s, 4, 7, 8, 2, pal.White);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildBadgePowered16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawRect(p, s, 6, 5, 4, 8, pal.White);
            MceUiThemeKit.DrawRect(p, s, 7, 13, 2, 2, pal.Primary);
            MceUiThemeKit.DrawLine(p, s, 5, 5, 3, 3, pal.Secondary);
            MceUiThemeKit.DrawLine(p, s, 10, 5, 12, 3, pal.Secondary);
            MceUiThemeKit.DrawRect(p, s, 7, 1, 2, 4, pal.Warning);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildBadgeParachute16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawArc(p, s, 7.5f, 9f, 5.5f, 10f, 170f, pal.Accent);
            MceUiThemeKit.DrawArc(p, s, 7.5f, 9f, 4.5f, 15f, 165f, pal.Accent);
            MceUiThemeKit.DrawLine(p, s, 3, 9, 7, 4, pal.Secondary);
            MceUiThemeKit.DrawLine(p, s, 12, 9, 8, 4, pal.Secondary);
            MceUiThemeKit.DrawRect(p, s, 6, 2, 4, 3, pal.Success);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildBadgeLost16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawDisc(p, s, 7.5f, 7.5f, 6.2f, pal.Danger);
            MceUiThemeKit.DrawLine(p, s, 5, 5, 10, 10, pal.White, 2);
            MceUiThemeKit.DrawLine(p, s, 5, 10, 10, 5, pal.White, 2);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        private Texture2D BuildBadgeLaunch16(MceUiThemeKit.Palette pal)
        {
            const int s = 16;
            Color[] p = new Color[s * s];
            MceUiThemeKit.DrawFilledTriangle(p, s, new Vector2(7.5f, 14f), new Vector2(3f, 7f), new Vector2(12f, 7f), pal.Primary);
            MceUiThemeKit.DrawRect(p, s, 6, 2, 3, 6, pal.Success);
            return MceUiThemeKit.FinalizeIcon(s, p, pal.UseOutline, ownedTextures);
        }

        #endregion
    }
}
