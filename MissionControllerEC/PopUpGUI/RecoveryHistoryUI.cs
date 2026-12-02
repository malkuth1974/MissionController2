using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionControllerEC
{
    // MC3-REVIEW: Shared Recovery History ledger renderer used inline by both StageRecoveryEditorWindow (VAB/SPH)
    // and ContractBuilderWindow (Space Center Custom Mission Dossier) so UI and filtering logic live in one place.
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

        private FilterMode filter = FilterMode.Launches;
        private int expandedIndex = -1;
        private int expandedLaunchIndex = -1;
        private bool confirmClear;
        private float confirmClearExpire;
        private Vector2 scrollPos;

        private bool stylesInit;
        private GUIStyle boxStyle, rowStyle, launchRowStyle, headerStyle, mutedStyle, okStyle, warnStyle, redStyle, goldStyle, cyanStyle;
        private GUIStyle pillActiveStyle, pillIdleStyle;
        private Texture2D pillActiveTex, pillIdleTex, rowBgTex, launchBgTex;

        private void EnsureStyles()
        {
            if (stylesInit) return;
            stylesInit = true;

            pillActiveTex = MakeTex(new Color(0.14f, 0.36f, 0.56f, 0.95f));
            pillIdleTex = MakeTex(new Color(0.12f, 0.16f, 0.22f, 0.88f));
            rowBgTex = MakeTex(new Color(0.08f, 0.11f, 0.16f, 0.90f));
            launchBgTex = MakeTex(new Color(0.10f, 0.15f, 0.22f, 0.94f));

            boxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            rowStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            rowStyle.normal.background = rowBgTex;
            launchRowStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            launchRowStyle.normal.background = launchBgTex;

            headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.86f, 0.93f, 1f) } };
            cyanStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.45f, 0.85f, 1f) } };
            mutedStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, normal = { textColor = new Color(0.70f, 0.77f, 0.86f) } };
            okStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.45f, 0.95f, 0.58f) } };
            goldStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.84f, 0.35f) } };
            warnStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.76f, 0.35f) } };
            redStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.45f, 0.45f) } };

            pillActiveStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, normal = { background = pillActiveTex, textColor = Color.white }, hover = { background = pillActiveTex, textColor = Color.white } };
            pillIdleStyle = new GUIStyle(GUI.skin.button) { normal = { background = pillIdleTex, textColor = new Color(0.82f, 0.88f, 0.96f) }, hover = { background = pillActiveTex, textColor = Color.white } };
        }

        private static Texture2D MakeTex(Color c)
        {
            Texture2D t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        internal void DestroyTextures()
        {
            if (pillActiveTex != null) { UnityEngine.Object.Destroy(pillActiveTex); pillActiveTex = null; }
            if (pillIdleTex != null) { UnityEngine.Object.Destroy(pillIdleTex); pillIdleTex = null; }
            if (rowBgTex != null) { UnityEngine.Object.Destroy(rowBgTex); rowBgTex = null; }
            if (launchBgTex != null) { UnityEngine.Object.Destroy(launchBgTex); launchBgTex = null; }
            stylesInit = false;
        }

        internal void Draw(float listHeight)
        {
            EnsureStyles();

            IReadOnlyList<LaunchHistoryEntry> launches = StageRecoveryEngine.Launches;
            IReadOnlyList<RecoveryHistoryEntry> all = StageRecoveryEngine.History;

            double grossLaunchSpend = 0.0;
            for (int i = 0; i < launches.Count; i++)
                grossLaunchSpend += launches[i].LaunchCost;

            int totalRecovered = 0, totalLost = 0;
            double totalNet = 0.0;
            for (int i = 0; i < all.Count; i++)
            {
                RecoveryHistoryEntry e = all[i];
                if (e.Recovered) totalRecovered++;
                else totalLost++;
                totalNet += e.NetRefund;
            }
            double savingsPct = grossLaunchSpend > 1.0 ? Math.Max(0.0, (totalNet / grossLaunchSpend) * 100.0) : 0.0;

            // Top Summary Strip
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(string.Format("Launches: {0}", launches.Count), cyanStyle, GUILayout.Width(100f));
                    GUILayout.Label(string.Format("Gross Spend: ${0:N0}", grossLaunchSpend), headerStyle, GUILayout.Width(185f));
                    GUILayout.Label(
                        string.Format("Recovered: {0}${1:N0}", totalNet >= 0 ? "+" : "-", Math.Abs(totalNet)),
                        totalNet >= 0 ? okStyle : redStyle,
                        GUILayout.Width(165f));
                    GUILayout.Label(
                        string.Format("Savings: {0:0.#}% ({1} ok / {2} lost)", savingsPct, totalRecovered, totalLost),
                        savingsPct > 0 ? okStyle : mutedStyle);
                    GUILayout.FlexibleSpace();

                    if (confirmClear && Time.unscaledTime > confirmClearExpire)
                        confirmClear = false;

                    string clearLabel = confirmClear ? "Confirm Clear?" : "Clear History";
                    if (GUILayout.Button(clearLabel, GUILayout.Width(110f), GUILayout.Height(22f)))
                    {
                        if (!confirmClear)
                        {
                            confirmClear = true;
                            confirmClearExpire = Time.unscaledTime + 4.0f;
                        }
                        else
                        {
                            StageRecoveryEngine.ClearHistory();
                            expandedIndex = -1;
                            expandedLaunchIndex = -1;
                            confirmClear = false;
                        }
                    }
                }

                GUILayout.Space(4f);

                // Filter Pills
                using (new GUILayout.HorizontalScope())
                {
                    DrawPill("Launches", FilterMode.Launches, 84f);
                    DrawPill("All Stages", FilterMode.All, 84f);
                    DrawPill("Recovered", FilterMode.Recovered, 88f);
                    DrawPill("Powered", FilterMode.Powered, 80f);
                    DrawPill("Parachute", FilterMode.Parachute, 88f);
                    DrawPill("Lost", FilterMode.Lost, 60f);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(string.Format("{0}/150 stages", all.Count), mutedStyle);
                }
            }

            GUILayout.Space(4f);

            // Scrollable Ledger
            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.Height(listHeight));
            if (filter == FilterMode.Launches)
                DrawLaunchesList(launches, all);
            else
                DrawStagesList(all);
            GUILayout.EndScrollView();
        }

        private void DrawLaunchesList(IReadOnlyList<LaunchHistoryEntry> launches, IReadOnlyList<RecoveryHistoryEntry> all)
        {
            if (launches.Count == 0)
            {
                using (new GUILayout.VerticalScope(rowStyle))
                {
                    GUILayout.Label("No launches recorded yet in this career save.", mutedStyle);
                }
                return;
            }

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
                        if (GUILayout.Button(isExpanded ? "▼" : "▶", GUILayout.Width(24f), GUILayout.Height(22f)))
                        {
                            expandedLaunchIndex = isExpanded ? -1 : i;
                            expandedIndex = -1;
                        }

                        GUILayout.Label("LAUNCH", cyanStyle, GUILayout.Width(68f));
                        GUILayout.Label(string.Format("{0} ({1})", l.CraftName, l.LaunchSite), headerStyle, GUILayout.Width(220f));
                        GUILayout.Label(FormatKspDate(l.UtSeconds), mutedStyle, GUILayout.Width(76f));
                        GUILayout.Label(string.Format("Cost: ${0:N0}", l.LaunchCost), mutedStyle, GUILayout.Width(118f));
                        GUILayout.Label(
                            string.Format("Rec: {0}${1:N0}", recoveredSum >= 0 ? "+" : "-", Math.Abs(recoveredSum)),
                            recoveredSum > 0 ? okStyle : (recoveredSum < 0 ? redStyle : mutedStyle),
                            GUILayout.Width(115f));
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(string.Format("Net: ${0:N0}", netCost), netCost < l.LaunchCost ? okStyle : headerStyle, GUILayout.Width(115f));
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
                                    DrawRow(j, all[j]);
                                    GUILayout.Space(2f);
                                }
                            }
                        }
                    }
                }

                GUILayout.Space(4f);
            }
        }

        private void DrawStagesList(IReadOnlyList<RecoveryHistoryEntry> all)
        {
            int shown = 0;
            for (int i = 0; i < all.Count; i++)
            {
                RecoveryHistoryEntry e = all[i];
                if (!MatchesFilter(e))
                    continue;

                shown++;
                DrawRow(i, e);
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

        private void DrawPill(string label, FilterMode mode, float width)
        {
            if (GUILayout.Button(label, filter == mode ? pillActiveStyle : pillIdleStyle, GUILayout.Width(width), GUILayout.Height(22f)))
            {
                filter = mode;
                expandedIndex = -1;
                expandedLaunchIndex = -1;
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

        private void DrawRow(int index, RecoveryHistoryEntry e)
        {
            bool isExpanded = expandedIndex == index;
            GUIStyle badgeStyle = e.Method == "Powered" ? okStyle : (e.Method == "Parachute" ? goldStyle : redStyle);
            string badgeText = e.Method == "Powered"
                ? (e.IsOrbital ? "POWERED ORBITAL" : "POWERED SPACEX")
                : (e.Method == "Parachute" ? "PARACHUTE" : "LOST");

            string stageText = e.UnitCount > 1 ? string.Format("{0} (x{1})", e.StageName, e.UnitCount) : e.StageName;
            string dateText = FormatKspDate(e.UtSeconds);

            using (new GUILayout.VerticalScope(rowStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(isExpanded ? "▼" : "▶", GUILayout.Width(24f), GUILayout.Height(22f)))
                        expandedIndex = isExpanded ? -1 : index;

                    GUILayout.Label(badgeText, badgeStyle, GUILayout.Width(130f));
                    GUILayout.Label(string.Format("{0}  •  {1}", e.CraftName, stageText), headerStyle, GUILayout.Width(250f));
                    GUILayout.Label(dateText, mutedStyle, GUILayout.Width(82f));
                    GUILayout.Label(string.Format("{0:N0} km", e.DistanceKm), mutedStyle, GUILayout.Width(68f));
                    GUILayout.Label(string.Format("Fees: -${0:N0}", e.TotalFees), e.TotalFees > 0 ? warnStyle : mutedStyle, GUILayout.Width(105f));
                    GUILayout.FlexibleSpace();

                    string netText = e.Recovered
                        ? string.Format("+${0:N0}", e.NetRefund)
                        : (e.NetRefund < 0 ? string.Format("-${0:N0}", -e.NetRefund) : "$0");
                    GUILayout.Label(netText, e.Recovered ? okStyle : redStyle, GUILayout.Width(90f));
                }

                if (!e.Recovered && !string.IsNullOrEmpty(e.Reason))
                    GUILayout.Label("Reason: " + e.Reason, mutedStyle);

                if (isExpanded)
                {
                    GUILayout.Space(4f);
                    using (new GUILayout.VerticalScope(boxStyle))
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
            if (utSeconds < 0) utSeconds = 0;
            int secondsPerDay = KSPUtil.dateTimeFormatter != null ? KSPUtil.dateTimeFormatter.Day : 21600;
            int daysPerYear = KSPUtil.dateTimeFormatter != null ? (KSPUtil.dateTimeFormatter.Year / Math.Max(1, secondsPerDay)) : 426;
            int totalDays = (int)(utSeconds / Math.Max(1, secondsPerDay));
            int year = (totalDays / Math.Max(1, daysPerYear)) + 1;
            int day = (totalDays % Math.Max(1, daysPerYear)) + 1;
            return string.Format("Y{0} D{1}", year, day);
        }
    }
}
