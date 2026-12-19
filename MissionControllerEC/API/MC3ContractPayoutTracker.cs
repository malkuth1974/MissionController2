using System;
using Contracts;

namespace MissionControllerEC
{
    /// <summary>
    /// Tracks live Career contract payouts (advances, objective milestones, and completions)
    /// and performs a one-time automatic backfill of previously finished contracts per save.
    /// Entries are stored in <see cref="MC3LedgerService"/> under <c>mission_payouts</c>.
    /// </summary>
    internal static class MC3ContractPayoutTracker
    {
        internal const string PayoutTypeAdvance = "Contract Advance";
        internal const string PayoutTypeMilestone = "Objective Milestone";
        internal const string PayoutTypeCompletion = "Contract Completion";

        private static bool suppressedAutoBackfillThisSession;

        internal static void ResetSessionState()
        {
            suppressedAutoBackfillThisSession = false;
        }

        internal static void SuppressAutoBackfillForSession()
        {
            suppressedAutoBackfillThisSession = true;
        }

        private static bool IsCareerMode()
        {
            return HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER;
        }

        private static double ResolveCurrentUt(double candidateUt)
        {
            if (!double.IsNaN(candidateUt) && !double.IsInfinity(candidateUt) && candidateUt > 0.0)
                return candidateUt;

            return Planetarium.fetch != null ? Planetarium.GetUniversalTime() : 0.0;
        }

        private static string GetContractGuidKey(Contract contract)
        {
            if (contract == null || contract.ContractGuid == Guid.Empty)
                return string.Empty;

            return contract.ContractGuid.ToString("N");
        }

        private static string CleanTitle(Contract contract)
        {
            if (contract == null || string.IsNullOrWhiteSpace(contract.Title))
                return "Unnamed Contract";

            return contract.Title.Trim();
        }

        private static string BuildParameterKey(Contract contract, ContractParameter parameter)
        {
            int index = 0;
            if (contract != null && contract.AllParameters != null)
            {
                int i = 0;
                foreach (ContractParameter p in contract.AllParameters)
                {
                    if (ReferenceEquals(p, parameter))
                    {
                        index = i;
                        break;
                    }
                    i++;
                }
            }

            string idPart = parameter != null && !string.IsNullOrWhiteSpace(parameter.ID)
                ? parameter.ID.Trim()
                : "param";
            return idPart + "_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // =====================================================================
        // Live Contract Payout Recording (called from instance GameEvents)
        // =====================================================================

        /// <summary>Logs a contract's upfront advance funds when accepted in Career mode.</summary>
        internal static void RecordContractAccepted(Contract contract)
        {
            if (!IsCareerMode() || contract == null)
                return;

            double funds = contract.FundsAdvance;
            if (double.IsNaN(funds) || double.IsInfinity(funds) || funds <= 0.0)
                return;

            string guidKey = GetContractGuidKey(contract);
            string entryId = string.IsNullOrEmpty(guidKey) ? null : "mp_adv_" + guidKey;
            string desc = PayoutTypeAdvance + " \u2014 " + CleanTitle(contract);
            double ut = ResolveCurrentUt(contract.DateAccepted);

            MC3LedgerService.RecordEntryIfAbsent(
                entryId,
                MC3LedgerService.DefaultCoreModId,
                MC3LedgerService.MissionPayoutsCategory,
                desc,
                funds,
                ut);
        }

        /// <summary>Logs a contract's completion reward funds when completed in Career mode.</summary>
        internal static void RecordContractCompleted(Contract contract)
        {
            if (!IsCareerMode() || contract == null)
                return;

            double funds = contract.FundsCompletion;
            if (double.IsNaN(funds) || double.IsInfinity(funds) || funds <= 0.0)
                return;

            string title = CleanTitle(contract);
            double ut = ResolveCurrentUt(contract.DateFinished);
            string guidKey = GetContractGuidKey(contract);
            string entryId = string.IsNullOrEmpty(guidKey) ? null : "mp_comp_" + guidKey;

            if (MC3LedgerService.HasMissionPayoutCompletion(title, ut))
                return;

            string desc = PayoutTypeCompletion + " \u2014 " + title;
            MC3LedgerService.RecordEntryIfAbsent(
                entryId,
                MC3LedgerService.DefaultCoreModId,
                MC3LedgerService.MissionPayoutsCategory,
                desc,
                funds,
                ut);
        }

        /// <summary>Logs an individual objective's completion reward when it transitions to Complete.</summary>
        internal static void RecordParameterCompleted(Contract contract, ContractParameter parameter)
        {
            if (!IsCareerMode() || contract == null || parameter == null)
                return;

            if (parameter.State != ParameterState.Complete)
                return;

            double funds = parameter.FundsCompletion;
            if (double.IsNaN(funds) || double.IsInfinity(funds) || funds <= 0.0)
                return;

            string guidKey = GetContractGuidKey(contract);
            string paramKey = BuildParameterKey(contract, parameter);
            string entryId = string.IsNullOrEmpty(guidKey)
                ? null
                : "mp_param_" + guidKey + "_" + paramKey;

            string contractTitle = CleanTitle(contract);
            string paramTitle = string.IsNullOrWhiteSpace(parameter.Title) ? string.Empty : parameter.Title.Trim();
            string desc = string.IsNullOrEmpty(paramTitle)
                ? PayoutTypeMilestone + " \u2014 " + contractTitle
                : string.Format("{0} \u2014 {1} ({2})", PayoutTypeMilestone, contractTitle, paramTitle);

            double ut = ResolveCurrentUt(0.0);
            MC3LedgerService.RecordEntryIfAbsent(
                entryId,
                MC3LedgerService.DefaultCoreModId,
                MC3LedgerService.MissionPayoutsCategory,
                desc,
                funds,
                ut);
        }

        // =====================================================================
        // Finished Contract Backfill (Automatic One-Time & Dev Manual)
        // =====================================================================

        private static bool HasEligibleCompletedContracts()
        {
            if (ContractSystem.Instance == null || ContractSystem.Instance.ContractsFinished == null)
                return false;

            var finished = ContractSystem.Instance.ContractsFinished;
            for (int i = 0; i < finished.Count; i++)
            {
                Contract c = finished[i];
                if (c == null || c.ContractState != Contract.State.Completed)
                    continue;

                if (!double.IsNaN(c.FundsCompletion) && !double.IsInfinity(c.FundsCompletion) && c.FundsCompletion > 0.0)
                    return true;

                if (c.AllParameters != null)
                {
                    foreach (ContractParameter p in c.AllParameters)
                    {
                        if (p != null && p.State == ParameterState.Complete &&
                            !double.IsNaN(p.FundsCompletion) && !double.IsInfinity(p.FundsCompletion) && p.FundsCompletion > 0.0)
                            return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Automatically imports previously finished Career contracts once per save
        /// as soon as <see cref="ContractSystem.Instance"/> is ready.
        /// </summary>
        internal static void TryAutoBackfillFinishedContracts()
        {
            // Bug fix — Lesson learned: MissionControllerEC.Start() can run before ScenarioModule.OnLoad()
            // or before ContractSystem populates ContractsFinished, which previously marked
            // finishedContractsImported = True with 0 entries. Require IsLoaded, non-empty ContractsFinished,
            // and CurrentFinishedImportVersion—and self-heal if Mission Payouts is empty despite eligible
            // completed contracts (unless the user explicitly cleared history in this session).
            if (!IsCareerMode() || !MC3LedgerService.IsLoaded || suppressedAutoBackfillThisSession)
                return;

            if (ContractSystem.Instance == null ||
                ContractSystem.Instance.ContractsFinished == null ||
                ContractSystem.Instance.ContractsFinished.Count == 0)
                return;

            bool needsVersionUpgrade = MC3LedgerService.FinishedContractsImportVersion < MC3LedgerService.CurrentFinishedImportVersion;
            bool needsEmptyListHeal = !MC3LedgerService.HasMissionPayoutEntries() && HasEligibleCompletedContracts();
            if (!needsVersionUpgrade && !needsEmptyListHeal)
                return;

            int imported = BackfillFinishedContracts();
            if (imported > 0 || !HasEligibleCompletedContracts())
            {
                MC3LedgerService.FinishedContractsImported = true;
                MC3LedgerService.FinishedContractsImportVersion = MC3LedgerService.CurrentFinishedImportVersion;
            }
            MC3LedgerService.SaveExternalFile();

            if (imported > 0)
                UnityEngine.Debug.Log("[MCE Ledger] Auto-imported " + imported + " finished contract(s) into Mission Payouts.");
        }

        /// <summary>
        /// Scans <see cref="ContractSystem.ContractsFinished"/> and imports any unrecorded
        /// contract completions and completed parameter milestones into Mission Payouts.
        /// Deduplicates by ContractGuid and Title+DateFinished.
        /// </summary>
        internal static int BackfillFinishedContracts()
        {
            if (!IsCareerMode() || ContractSystem.Instance == null || ContractSystem.Instance.ContractsFinished == null)
                return 0;

            int importedContracts = 0;
            var finished = ContractSystem.Instance.ContractsFinished;
            for (int i = 0; i < finished.Count; i++)
            {
                Contract c = finished[i];
                if (c == null || c.ContractState != Contract.State.Completed)
                    continue;

                string title = CleanTitle(c);
                // Bug fix — Lesson learned: Stock CONTRACT_FINISHED entries often have DateFinished == 0;
                // falling back to Planetarium.GetUniversalTime() stamped backfilled contracts with "now",
                // causing Quickload/Revert future-UT pruning to delete them. Fall back to DateAccepted or 0.0.
                double ut = (!double.IsNaN(c.DateFinished) && !double.IsInfinity(c.DateFinished) && c.DateFinished > 0.0)
                    ? c.DateFinished
                    : ((!double.IsNaN(c.DateAccepted) && !double.IsInfinity(c.DateAccepted) && c.DateAccepted > 0.0)
                        ? c.DateAccepted
                        : 0.0);
                string guidKey = GetContractGuidKey(c);

                // Deduplicate by Title+DateFinished when ContractGuid is unavailable.
                if (string.IsNullOrEmpty(guidKey) && MC3LedgerService.HasMissionPayoutCompletion(title, ut))
                    continue;

                bool contractRecorded = false;
                if (!double.IsNaN(c.FundsCompletion) && !double.IsInfinity(c.FundsCompletion) && c.FundsCompletion > 0.0)
                {
                    string compId = string.IsNullOrEmpty(guidKey) ? null : "mp_comp_" + guidKey;
                    if ((string.IsNullOrEmpty(compId) || !MC3LedgerService.HasEntryById(compId)) &&
                        !MC3LedgerService.HasMissionPayoutCompletion(title, ut))
                    {
                        string desc = PayoutTypeCompletion + " \u2014 " + title;
                        if (MC3LedgerService.RecordEntryIfAbsent(
                            compId,
                            MC3LedgerService.DefaultCoreModId,
                            MC3LedgerService.MissionPayoutsCategory,
                            desc,
                            c.FundsCompletion,
                            ut))
                        {
                            contractRecorded = true;
                        }
                    }
                }

                if (c.AllParameters != null)
                {
                    int paramIdx = 0;
                    foreach (ContractParameter p in c.AllParameters)
                    {
                        if (p != null && p.State == ParameterState.Complete &&
                            !double.IsNaN(p.FundsCompletion) && !double.IsInfinity(p.FundsCompletion) && p.FundsCompletion > 0.0)
                        {
                            string idPart = string.IsNullOrWhiteSpace(p.ID) ? "param" : p.ID.Trim();
                            string paramId = string.IsNullOrEmpty(guidKey)
                                ? null
                                : "mp_param_" + guidKey + "_" + idPart + "_" + paramIdx.ToString(System.Globalization.CultureInfo.InvariantCulture);
                            string pTitle = string.IsNullOrWhiteSpace(p.Title) ? string.Empty : p.Title.Trim();
                            string pDesc = string.IsNullOrEmpty(pTitle)
                                ? PayoutTypeMilestone + " \u2014 " + title
                                : string.Format("{0} \u2014 {1} ({2})", PayoutTypeMilestone, title, pTitle);

                            if (MC3LedgerService.RecordEntryIfAbsent(
                                paramId,
                                MC3LedgerService.DefaultCoreModId,
                                MC3LedgerService.MissionPayoutsCategory,
                                pDesc,
                                p.FundsCompletion,
                                ut))
                            {
                                contractRecorded = true;
                            }
                        }
                        paramIdx++;
                    }
                }

                if (contractRecorded)
                    importedContracts++;
            }

            return importedContracts;
        }
    }
}
