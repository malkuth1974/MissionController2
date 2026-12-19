using System;
using System.Collections.Generic;
using Contracts;
using MissionControllerEC.MCEContracts;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Read-only Active Contracts Reader rendered inside <see cref="ContractBuilderWindow"/>
    /// during Flight so players can inspect all current contracts, briefings, payouts, and
    /// green checkmark / red X objective statuses without creating or editing contracts in flight.
    /// </summary>
    internal partial class ContractBuilderWindow
    {
        private bool flightReaderMc3Only;
        private readonly HashSet<Guid> collapsedReaderContractIds = new HashSet<Guid>();
        private readonly HashSet<Guid> expandedReaderStoryIds = new HashSet<Guid>();

        private void DrawActiveContractsReaderView()
        {
            List<Contract> allActive = new List<Contract>();
            List<Contract> mc3Active = new List<Contract>();

            if (ContractSystem.Instance != null && ContractSystem.Instance.Contracts != null)
            {
                for (int i = 0; i < ContractSystem.Instance.Contracts.Count; i++)
                {
                    Contract c = ContractSystem.Instance.Contracts[i];
                    if (c == null || c.ContractState != Contract.State.Active)
                        continue;

                    allActive.Add(c);
                    if (IsMissionControllerContract(c))
                        mc3Active.Add(c);
                }
            }

            List<Contract> visible = flightReaderMc3Only ? mc3Active : allActive;

            // Pinned reader header & filter toolbar above scroll area.
            using (new GUILayout.VerticalScope(headerBoxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    Texture2D headerIcon = dossierIcons != null ? dossierIcons.GetMastheadIcon("Contracts") : null;
                    DrawInlineIcon(headerIcon, 18f);
                    GUILayout.Space(6f);

                    string vesselText = FlightGlobals.ActiveVessel != null
                        ? "  \u2022  Active Vessel: " + FlightGlobals.ActiveVessel.vesselName
                        : string.Empty;
                    GUILayout.Label(
                        string.Format("Active Contracts in Progress ({0}){1}", allActive.Count, vesselText),
                        sectionTitleStyle);
                    GUILayout.FlexibleSpace();

                    GUILayout.Label("READ-ONLY", statusPillActiveStyle, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
                }

                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(
                        string.Format("All Active ({0})", allActive.Count),
                        !flightReaderMc3Only ? activeTabBtnStyle : BtnStyle,
                        GUILayout.Width(120f),
                        GUILayout.Height(24f)))
                    {
                        flightReaderMc3Only = false;
                    }

                    GUILayout.Space(4f);
                    if (GUILayout.Button(
                        string.Format("MC3 Contracts ({0})", mc3Active.Count),
                        flightReaderMc3Only ? activeTabBtnStyle : BtnStyle,
                        GUILayout.Width(145f),
                        GUILayout.Height(24f)))
                    {
                        flightReaderMc3Only = true;
                    }

                    GUILayout.FlexibleSpace();

                    if (GUILayout.Button("Expand All", BtnStyle, GUILayout.Width(94f), GUILayout.Height(24f)))
                        collapsedReaderContractIds.Clear();

                    GUILayout.Space(4f);
                    if (GUILayout.Button("Collapse All", BtnStyle, GUILayout.Width(98f), GUILayout.Height(24f)))
                    {
                        for (int i = 0; i < visible.Count; i++)
                        {
                            if (visible[i] != null)
                                collapsedReaderContractIds.Add(visible[i].ContractGuid);
                        }
                    }
                }
            }

            GUILayout.Space(4f);

            bodyScrollPos = GUILayout.BeginScrollView(bodyScrollPos, GUILayout.ExpandHeight(true));
            // Bug fix — Lesson learned: Always pair BeginScrollView with EndScrollView in try/finally and
            // isolate each contract card so a throwing modded Contract/Parameter never breaks the Flight window.
            try
            {
                if (ContractSystem.Instance == null)
                {
                    using (new GUILayout.VerticalScope(boxStyle))
                    {
                        // Bug fix — Lesson learned: Stock ContractSystem only runs in Career mode (not Science mode).
                        GUILayout.Label("Contracts are only available in Career mode.", warningStyle);
                    }
                }
                else if (visible.Count == 0)
                {
                    using (new GUILayout.VerticalScope(boxStyle))
                    {
                        string emptyMsg = flightReaderMc3Only && allActive.Count > 0
                            ? "No active Mission Controller contracts right now. Switch to 'All Active' to view stock or other mod contracts."
                            : "No active contracts are currently in progress. Visit Mission Control at Space Center to accept new contracts.";
                        GUILayout.Label(emptyMsg, mutedLabelStyle);
                    }
                }
                else
                {
                    for (int i = 0; i < visible.Count; i++)
                    {
                        try
                        {
                            DrawActiveContractCard(visible[i]);
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning("[MCE FlightReader] Failed to render active contract card: " + ex.Message);
                            using (new GUILayout.VerticalScope(boxStyle))
                            {
                                GUILayout.Label("One active contract could not be displayed right now.", warningStyle);
                            }
                        }

                        if (i < visible.Count - 1)
                            GUILayout.Space(5f);
                    }
                }
            }
            finally
            {
                GUILayout.EndScrollView();
            }
        }

        private void DrawActiveContractCard(Contract c)
        {
            if (c == null)
                return;

            Guid id = c.ContractGuid;
            bool isCollapsed = collapsedReaderContractIds.Contains(id);
            bool showFullStory = expandedReaderStoryIds.Contains(id);
            bool isMc3 = IsMissionControllerContract(c);

            int doneCount;
            int totalCount;
            CountObjectiveProgress(c, out doneCount, out totalCount);

            string agencyName = c.Agent != null
                ? (!string.IsNullOrEmpty(c.Agent.Title) ? c.Agent.Title : c.Agent.Name)
                : "Mission Control";
            Texture logoTex = c.Agent != null
                ? (Texture)(c.Agent.LogoScaled != null ? c.Agent.LogoScaled : c.Agent.Logo)
                : null;

            string deadlineText = FormatRemainingDeadline(c);

            using (new GUILayout.VerticalScope(boxStyle))
            {
                // Top contract summary row
                using (new GUILayout.HorizontalScope())
                {
                    using (new GUILayout.VerticalScope(subtleCardStyle, GUILayout.Width(58f), GUILayout.Height(38f)))
                    {
                        Rect slot = GUILayoutUtility.GetRect(50f, 30f);
                        if (logoTex != null)
                            GUI.DrawTexture(slot, logoTex, ScaleMode.ScaleToFit);
                        else
                            GUI.Label(slot, isMc3 ? "MCE" : "AGY", smallMutedStyle);
                    }

                    GUILayout.Space(8f);

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label(string.IsNullOrEmpty(c.Title) ? "Untitled Contract" : c.Title, goldHeaderStyle);
                        string progressPart = totalCount > 0
                            ? string.Format("  \u2022  Objectives: {0}/{1} Complete", doneCount, totalCount)
                            : string.Empty;
                        GUILayout.Label(
                            string.Format("{0}  \u2022  {1}{2}", agencyName, deadlineText, progressPart),
                            totalCount > 0 && doneCount == totalCount ? statusActiveStyle : smallMutedStyle);
                    }

                    GUILayout.FlexibleSpace();

                    if (isMc3)
                    {
                        GUILayout.Label("MC3", statusPillReadyStyle, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
                        GUILayout.Space(4f);
                    }

                    GUIStyle prestigeStyle = c.Prestige == Contract.ContractPrestige.Exceptional
                        ? statusPillWarnStyle
                        : (c.Prestige == Contract.ContractPrestige.Significant ? statusPillActiveStyle : statusPillReadyStyle);
                    GUILayout.Label(c.Prestige.ToString(), prestigeStyle, GUILayout.ExpandWidth(false), GUILayout.Height(20f));
                    GUILayout.Space(6f);

                    if (GUILayout.Button(isCollapsed ? "Read \u25be" : "Hide \u25b4", BtnStyle, GUILayout.Width(72f), GUILayout.Height(22f)))
                    {
                        if (isCollapsed)
                            collapsedReaderContractIds.Remove(id);
                        else
                            collapsedReaderContractIds.Add(id);
                    }
                }

                if (isCollapsed)
                    return;

                // Briefing / Synopsis
                string synopsis = (c.Synopsys ?? string.Empty).Trim();
                string description = (c.Description ?? string.Empty).Trim();
                bool hasSeparateStory = !string.IsNullOrEmpty(description) && !string.Equals(description, synopsis, StringComparison.Ordinal);

                if (!string.IsNullOrEmpty(synopsis) || !string.IsNullOrEmpty(description))
                {
                    GUILayout.Space(4f);
                    GUILayout.Label(!string.IsNullOrEmpty(synopsis) ? synopsis : description, mutedLabelStyle);

                    if (hasSeparateStory)
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button(showFullStory ? "Hide Full Briefing \u25b4" : "Full Briefing \u25be", BtnStyle, GUILayout.Width(138f), GUILayout.Height(20f)))
                            {
                                if (showFullStory)
                                    expandedReaderStoryIds.Remove(id);
                                else
                                    expandedReaderStoryIds.Add(id);
                            }
                            GUILayout.FlexibleSpace();
                        }

                        if (showFullStory)
                        {
                            GUILayout.Space(2f);
                            GUILayout.Label(description, smallMutedStyle);
                        }
                    }
                }

                // Objectives Checklist with Green Check / Red X icons
                GUILayout.Space(5f);
                using (new GUILayout.VerticalScope(subtleCardStyle))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.Label("Mission Objectives", cardTitleStyle);
                        GUILayout.FlexibleSpace();
                        if (totalCount > 0)
                        {
                            GUILayout.Label(
                                string.Format("{0} / {1} Complete", doneCount, totalCount),
                                doneCount == totalCount ? statusActiveStyle : smallMutedStyle);
                        }
                    }

                    GUILayout.Space(3f);

                    if (c.ParameterCount == 0)
                    {
                        GUILayout.Label("No listed objectives for this contract.", smallMutedStyle);
                    }
                    else
                    {
                        for (int i = 0; i < c.ParameterCount; i++)
                            DrawContractParameterNode(c.GetParameter(i), 0);
                    }
                }

                // Read-only payout breakdown
                GUILayout.Space(4f);
                DrawReadOnlyRewardsLine(c);
            }
        }

        private void DrawContractParameterNode(ContractParameter p, int depth)
        {
            // Bug fix — Lesson learned: Cap recursion depth so cyclic or deeply nested modded parameter trees cannot overflow.
            if (p == null || depth > 8)
                return;

            string title = (p.Title ?? string.Empty).Trim();
            int nextDepth = depth;

            if (!string.IsNullOrEmpty(title))
            {
                bool isDone = p.State == ParameterState.Complete;
                bool isFailed = p.State == ParameterState.Failed;
                Texture2D icon = dossierIcons != null
                    ? dossierIcons.GetStatusIcon(isDone ? DossierStatusIcon.CheckOk : DossierStatusIcon.CheckFail)
                    : null;

                string displayText = title;
                if (p.Optional)
                    displayText += " (Optional)";
                if (isFailed)
                    displayText += " [Failed]";

                GUIStyle rowStyle = isDone ? cardGreenTitleStyle : (isFailed ? warningStyle : mutedLabelStyle);

                using (new GUILayout.HorizontalScope())
                {
                    if (depth > 0)
                        GUILayout.Space(depth * 18f);

                    DrawInlineIcon(icon, 16f);
                    GUILayout.Space(6f);

                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label(displayText, rowStyle);
                        string notes = (p.Notes ?? string.Empty).Trim();
                        if (!string.IsNullOrEmpty(notes))
                            GUILayout.Label(notes, smallMutedStyle);
                    }
                }
                GUILayout.Space(2f);
                nextDepth = depth + 1;
            }

            for (int i = 0; i < p.ParameterCount; i++)
                DrawContractParameterNode(p.GetParameter(i), nextDepth);
        }

        private void DrawReadOnlyRewardsLine(Contract c)
        {
            // Bug fix — Lesson learned: Skip NaN/Infinity contract and parameter rewards so a single
            // malformed modded parameter cannot poison the summed payout display.
            double compFunds = IsFinitePositive(c.FundsCompletion) ? c.FundsCompletion : 0.0;
            double failFunds = IsFinitePositive(c.FundsFailure) ? c.FundsFailure : 0.0;
            float compSci = IsFinitePositive(c.ScienceCompletion) ? c.ScienceCompletion : 0f;
            float compRep = IsFinitePositive(c.ReputationCompletion) ? c.ReputationCompletion : 0f;

            if (c.AllParameters != null)
            {
                foreach (ContractParameter p in c.AllParameters)
                {
                    if (p == null)
                        continue;
                    if (IsFinitePositive(p.FundsCompletion))
                        compFunds += p.FundsCompletion;
                    if (IsFinitePositive(p.ScienceCompletion))
                        compSci += p.ScienceCompletion;
                    if (IsFinitePositive(p.ReputationCompletion))
                        compRep += p.ReputationCompletion;
                }
            }

            List<string> parts = new List<string>();
            if (compFunds > 0.5)
                parts.Add(string.Format("Complete +${0:N0}", compFunds));
            if (failFunds > 0.5)
                parts.Add(string.Format("Failure -${0:N0}", failFunds));
            if (compSci > 0.05f)
                parts.Add(string.Format("+{0:0.#} Sci", compSci));
            if (compRep > 0.05f)
                parts.Add(string.Format("+{0:0.#} Rep", compRep));

            string rewardLine = parts.Count > 0
                ? "Contract Rewards: " + string.Join("   |   ", parts.ToArray())
                : "Contract Rewards: Standard Mission Credit";
            GUILayout.Label(rewardLine, smallMutedStyle);
        }

        private static bool IsMissionControllerContract(Contract c)
        {
            if (c == null)
                return false;
            if (c is CustomContractBase)
                return true;
            string ns = c.GetType().Namespace ?? string.Empty;
            return ns.StartsWith("MissionControllerEC", StringComparison.Ordinal);
        }

        private static bool IsFinitePositive(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0.0;
        }

        private static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }

        private static void CountObjectiveProgress(Contract c, out int doneCount, out int totalCount)
        {
            doneCount = 0;
            totalCount = 0;
            if (c == null)
                return;

            for (int i = 0; i < c.ParameterCount; i++)
                AccumulateObjectiveCounts(c.GetParameter(i), ref doneCount, ref totalCount, 0);
        }

        private static void AccumulateObjectiveCounts(ContractParameter p, ref int doneCount, ref int totalCount, int depth)
        {
            // Bug fix — Lesson learned: Cap recursion depth to match DrawContractParameterNode and guard cyclic trees.
            if (p == null || depth > 8)
                return;

            if (!string.IsNullOrEmpty(p.Title))
            {
                totalCount++;
                if (p.State == ParameterState.Complete)
                    doneCount++;
            }

            for (int i = 0; i < p.ParameterCount; i++)
                AccumulateObjectiveCounts(p.GetParameter(i), ref doneCount, ref totalCount, depth + 1);
        }

        private static string FormatRemainingDeadline(Contract c)
        {
            if (c == null || double.IsNaN(c.DateDeadline) || double.IsInfinity(c.DateDeadline) || c.DateDeadline <= 0.0)
                return "No Deadline";

            double remaining = c.DateDeadline - Planetarium.GetUniversalTime();
            // Bug fix — Lesson learned: Modded contracts using huge sentinel DateDeadline values
            // (or NaN/Infinity) cause KSPUtil.PrintTimeCompact to throw OverflowException or print NaN/+Inf.
            if (double.IsNaN(remaining) || double.IsInfinity(remaining) || remaining > 3.1536e12)
                return "No Deadline";

            if (remaining <= 0.0)
                return "Deadline Expired";

            return "Expires in " + KSPUtil.PrintTimeCompact(remaining, false);
        }
    }
}
